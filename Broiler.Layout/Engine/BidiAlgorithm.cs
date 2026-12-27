using System;
using System.Collections.Generic;
using System.Text;

namespace Broiler.Layout.Engine;

/// <summary>
/// The Unicode Bidirectional Algorithm (UAX #9): which way each character of a paragraph runs. An even embedding level
/// is from left to right, and an odd one from right to left.
/// </summary>
/// <remarks>
/// The levels are those of the paragraph. What rule L1 says of the white space at the end of a line, and the order that
/// rule L2 puts a line in, are for whoever knows the lines (<see cref="BidiParagraphs"/>).
/// </remarks>
internal static class BidiAlgorithm
{
    private const int MaxDepth = 125;

    /// <summary>How many brackets may be open at once before none in the run is paired any more (BD16).</summary>
    private const int MaxOpenBrackets = 63;

    /// <summary>
    /// Whether the first strong character of <paramref name="text"/> is a right-to-left one (P2), null if it has none. What
    /// is in an isolate does not count.
    /// </summary>
    internal static bool? IsRightToLeft(ReadOnlySpan<char> text)
    {
        int isolates = 0;
        foreach (Rune character in text.EnumerateRunes())
        {
            switch (BidiCharacters.ClassOf(character.Value))
            {
                case BidiClass.L when isolates == 0:
                    return false;
                case BidiClass.R or BidiClass.AL when isolates == 0:
                    return true;
                case BidiClass.LRI or BidiClass.RLI or BidiClass.FSI:
                    isolates++;
                    break;
                case BidiClass.PDI when isolates > 0:
                    isolates--;
                    break;
            }
        }

        return null;
    }

    /// <summary>Whether the last strong character of <paramref name="text"/> is a right-to-left one, null if it has none.</summary>
    internal static bool? EndsRightToLeft(ReadOnlySpan<char> text)
    {
        bool? isRightToLeft = null;
        foreach (Rune character in text.EnumerateRunes())
        {
            if (BidiCharacters.ClassOf(character.Value) is var type and (BidiClass.L or BidiClass.R or BidiClass.AL))
                isRightToLeft = type != BidiClass.L;
        }

        return isRightToLeft;
    }

    /// <summary>
    /// Puts out the embedding level of each UTF-16 unit of <paramref name="text"/>, a paragraph that runs from right to left
    /// or from left to right.
    /// </summary>
    internal static void Resolve(ReadOnlySpan<char> text, bool isRightToLeft, Span<byte> levels)
    {
        var characters = new List<int>(text.Length);
        foreach (Rune character in text.EnumerateRunes())
            characters.Add(character.Value);

        byte[] resolved = new Paragraph([.. characters], isRightToLeft).Resolve();

        // A character that is half of a pair is read as one that is not (U+FFFD), which is as long.
        int at = 0;
        for (int i = 0; i < resolved.Length; i++)
        {
            for (int length = characters[i] > char.MaxValue ? 2 : 1; length > 0; length--)
                levels[at++] = resolved[i];
        }
    }

    private sealed class Paragraph
    {
        private readonly int[] _characters;
        private readonly byte _base;
        private readonly byte[] _levels;

        // The class as the rules change it, and what it was before the W rules did.
        private readonly BidiClass[] _classes;
        private readonly BidiClass[] _before;

        // For an isolate initiator the PDI that ends the isolate, and for that the initiator, or -1.
        private readonly int[] _match;

        internal Paragraph(int[] characters, bool isRightToLeft)
        {
            _characters = characters;
            _base = isRightToLeft ? (byte)1 : (byte)0;
            _levels = new byte[characters.Length];
            _classes = Array.ConvertAll(characters, BidiCharacters.ClassOf);
            _match = new int[characters.Length];
            _before = [];

            Array.Fill(_match, -1);
            var open = new Stack<int>();
            for (int i = 0; i < characters.Length; i++)
            {
                if (IsIsolateInitiator(_classes[i]))
                {
                    open.Push(i);
                }
                else if (_classes[i] == BidiClass.PDI && open.TryPop(out int initiator))
                {
                    _match[i] = initiator;
                    _match[initiator] = i;
                }
            }

            BidiClass[] original = [.. _classes];
            List<int> kept = ResolveExplicitLevels();
            _before = [.. _classes];

            foreach (List<int> sequence in IsolatingRunSequences(kept, out var edges))
            {
                var (start, end) = edges[sequence];
                ResolveWeakTypes(sequence, start);
                ResolveBrackets(sequence, start);
                ResolveNeutrals(sequence, start, end);
                ResolveImplicitLevels(sequence);
            }

            Finish(original);
        }

        internal byte[] Resolve() => _levels;

        private static bool IsIsolateInitiator(BidiClass type) => type is BidiClass.LRI or BidiClass.RLI or BidiClass.FSI;

        private static BidiClass DirectionOf(int level) => (level & 1) == 0 ? BidiClass.L : BidiClass.R;

        /// <summary>X1 to X8. Gives the characters that X9 does not remove.</summary>
        private List<int> ResolveExplicitLevels()
        {
            var kept = new List<int>(_characters.Length);
            var stack = new Stack<(byte Level, BidiClass? Override, bool IsIsolate)>();
            stack.Push((_base, null, false));
            int overflowIsolates = 0, overflowEmbeddings = 0, validIsolates = 0;

            for (int i = 0; i < _characters.Length; i++)
            {
                BidiClass type = _classes[i];
                var (level, direction, _) = stack.Peek();
                _levels[i] = level;

                switch (type)
                {
                    case BidiClass.RLE or BidiClass.LRE or BidiClass.RLO or BidiClass.LRO:
                    {
                        bool isRightToLeft = type is BidiClass.RLE or BidiClass.RLO;
                        if (NextLevel(level, isRightToLeft) is { } next && overflowIsolates == 0 && overflowEmbeddings == 0)
                        {
                            stack.Push((next, type == BidiClass.RLO ? BidiClass.R : type == BidiClass.LRO ? BidiClass.L : null, false));
                        }
                        else if (overflowIsolates == 0)
                        {
                            overflowEmbeddings++;
                        }

                        break;
                    }

                    case BidiClass.LRI or BidiClass.RLI or BidiClass.FSI:
                    {
                        bool isRightToLeft = type == BidiClass.RLI || type == BidiClass.FSI && IsIsolatedTextRightToLeft(i);
                        if (direction is { } forced)
                            _classes[i] = forced;

                        kept.Add(i);
                        if (NextLevel(level, isRightToLeft) is { } next && overflowIsolates == 0 && overflowEmbeddings == 0)
                        {
                            validIsolates++;
                            stack.Push((next, null, true));
                        }
                        else
                        {
                            overflowIsolates++;
                        }

                        break;
                    }

                    case BidiClass.PDI:
                    {
                        if (overflowIsolates > 0)
                        {
                            overflowIsolates--;
                        }
                        else if (validIsolates > 0)
                        {
                            overflowEmbeddings = 0;
                            while (!stack.Pop().IsIsolate)
                            {
                            }

                            validIsolates--;
                        }

                        (_levels[i], direction, _) = stack.Peek();
                        if (direction is { } forced)
                            _classes[i] = forced;

                        kept.Add(i);
                        break;
                    }

                    case BidiClass.PDF:
                        if (overflowIsolates == 0)
                        {
                            if (overflowEmbeddings > 0)
                                overflowEmbeddings--;
                            else if (stack.Count > 1 && !stack.Peek().IsIsolate)
                                stack.Pop();
                        }

                        break;

                    case BidiClass.BN:
                        break;

                    default:
                        if (direction is { } overridden)
                            _classes[i] = overridden;

                        kept.Add(i);
                        break;
                }
            }

            return kept;

            static byte? NextLevel(byte level, bool isRightToLeft)
            {
                int next = isRightToLeft ? (level + 1) | 1 : (level + 2) & ~1;
                return next <= MaxDepth ? (byte)next : null;
            }
        }

        private bool IsIsolatedTextRightToLeft(int initiator)
        {
            int end = _match[initiator] >= 0 ? _match[initiator] : _characters.Length;
            for (int i = initiator + 1; i < end; i++)
            {
                BidiClass type = BidiCharacters.ClassOf(_characters[i]);
                if (type is BidiClass.R or BidiClass.AL)
                    return true;

                if (type == BidiClass.L)
                    return false;

                if (IsIsolateInitiator(type))
                {
                    if (_match[i] < 0)
                        return false;

                    i = _match[i];
                }
            }

            return false;
        }

        /// <summary>
        /// X10: the runs of one level, those before and after an isolate taken together, and which way the text runs that is
        /// before and after each of them.
        /// </summary>
        private List<List<int>> IsolatingRunSequences(List<int> kept, out Dictionary<List<int>, (BidiClass Start, BidiClass End)> edges)
        {
            // Where a run of one level starts, in the kept characters, and which run each of those is in.
            var starts = new List<int>();
            var runOf = new Dictionary<int, int>();
            for (int k = 0; k < kept.Count; k++)
            {
                if (k == 0 || _levels[kept[k]] != _levels[kept[k - 1]])
                    starts.Add(k);

                if (_match[kept[k]] >= 0)
                    runOf[kept[k]] = starts.Count - 1;
            }

            var sequences = new List<List<int>>();
            edges = [];
            for (int first = 0; first < starts.Count; first++)
            {
                int opening = kept[starts[first]];
                if (IsMatchedPdi(opening))
                    continue;

                var sequence = new List<int>();
                int level = _levels[opening];
                int before = starts[first] > 0 ? _levels[kept[starts[first] - 1]] : _base;
                int after;
                for (int run = first; ;)
                {
                    int end = run + 1 < starts.Count ? starts[run + 1] : kept.Count;
                    sequence.AddRange(kept.GetRange(starts[run], end - starts[run]));

                    int last = kept[end - 1];
                    if (IsInitiator(last))
                    {
                        if (_match[last] >= 0 && runOf.TryGetValue(_match[last], out int next) && next != run)
                        {
                            run = next;
                            continue;
                        }

                        after = _base;
                    }
                    else
                    {
                        after = end < kept.Count ? _levels[kept[end]] : _base;
                    }

                    break;
                }

                sequences.Add(sequence);
                edges[sequence] = (DirectionOf(Math.Max(level, before)), DirectionOf(Math.Max(level, after)));
            }

            return sequences;

            bool IsInitiator(int i) => IsIsolateInitiator(BidiCharacters.ClassOf(_characters[i]));
            bool IsMatchedPdi(int i) => _match[i] >= 0 && !IsInitiator(i);
        }

        /// <summary>W1 to W7.</summary>
        private void ResolveWeakTypes(List<int> sequence, BidiClass start)
        {
            BidiClass previous = start;
            foreach (int i in sequence)
            {
                if (_classes[i] == BidiClass.NSM)
                    _classes[i] = IsIsolateInitiator(previous) || previous == BidiClass.PDI ? BidiClass.ON : previous;

                previous = _classes[i];
            }

            BidiClass strong = start;
            foreach (int i in sequence)
            {
                if (_classes[i] is BidiClass.L or BidiClass.R or BidiClass.AL)
                    strong = _classes[i];
                else if (_classes[i] == BidiClass.EN && strong == BidiClass.AL)
                    _classes[i] = BidiClass.AN;
            }

            foreach (int i in sequence)
            {
                if (_classes[i] == BidiClass.AL)
                    _classes[i] = BidiClass.R;
            }

            for (int k = 1; k < sequence.Count - 1; k++)
            {
                BidiClass type = _classes[sequence[k]], before = _classes[sequence[k - 1]], after = _classes[sequence[k + 1]];
                if (before == after && (type is BidiClass.ES or BidiClass.CS && before == BidiClass.EN || type == BidiClass.CS && before == BidiClass.AN))
                    _classes[sequence[k]] = before;
            }

            for (int k = 0; k < sequence.Count; k++)
            {
                if (_classes[sequence[k]] != BidiClass.ET)
                    continue;

                int end = k;
                while (end < sequence.Count && _classes[sequence[end]] == BidiClass.ET)
                    end++;

                bool isBesideNumber = k > 0 && _classes[sequence[k - 1]] == BidiClass.EN
                    || end < sequence.Count && _classes[sequence[end]] == BidiClass.EN;
                for (; k < end; k++)
                    _classes[sequence[k]] = isBesideNumber ? BidiClass.EN : BidiClass.ON;

                k--;
            }

            strong = start;
            foreach (int i in sequence)
            {
                if (_classes[i] is BidiClass.ES or BidiClass.CS)
                    _classes[i] = BidiClass.ON;
                else if (_classes[i] is BidiClass.L or BidiClass.R)
                    strong = _classes[i];
                else if (_classes[i] == BidiClass.EN && strong == BidiClass.L)
                    _classes[i] = BidiClass.L;
            }
        }

        /// <summary>N0: a pair of brackets runs as what is in it does, or as what is before it.</summary>
        private void ResolveBrackets(List<int> sequence, BidiClass start)
        {
            var open = new List<(int Closing, int At)>();
            var pairs = new List<(int Opening, int Closing)>();
            for (int k = 0; k < sequence.Count; k++)
            {
                if (_classes[sequence[k]] != BidiClass.ON)
                    continue;

                int character = Canonical(_characters[sequence[k]]);
                if (BidiCharacters.IsOpeningBracket(character))
                {
                    if (open.Count == MaxOpenBrackets)
                        return;

                    open.Add((BidiCharacters.MirrorOf(character), k));
                    continue;
                }

                int match = open.FindLastIndex(bracket => bracket.Closing == character);
                if (match >= 0)
                {
                    pairs.Add((open[match].At, k));
                    open.RemoveRange(match, open.Count - match);
                }
            }

            pairs.Sort();
            foreach (var (opening, closing) in pairs)
            {
                BidiClass embedding = DirectionOf(_levels[sequence[opening]]);
                bool holdsOther = false, holdsEmbedding = false;
                for (int k = opening + 1; k < closing && !holdsEmbedding; k++)
                {
                    BidiClass strong = StrongOf(_classes[sequence[k]]);
                    holdsEmbedding = strong == embedding;
                    holdsOther |= strong != BidiClass.ON && !holdsEmbedding;
                }

                if (!holdsEmbedding && !holdsOther)
                    continue;

                BidiClass direction = embedding;
                if (!holdsEmbedding)
                {
                    BidiClass before = start;
                    for (int k = opening - 1; k >= 0; k--)
                    {
                        if (StrongOf(_classes[sequence[k]]) is var strong && strong != BidiClass.ON)
                        {
                            before = strong;
                            break;
                        }
                    }

                    if (before != embedding)
                        direction = before;
                }

                Set(opening, direction);
                Set(closing, direction);
            }

            // The marks on a bracket go with it.
            void Set(int k, BidiClass direction)
            {
                do
                    _classes[sequence[k++]] = direction;
                while (k < sequence.Count && _before[sequence[k]] == BidiClass.NSM);
            }

            static int Canonical(int character) => character switch
            {
                0x2329 => 0x3008,
                0x232A => 0x3009,
                _ => character,
            };
        }

        /// <summary>L, or R for what counts as that among neutrals, numbers too. ON for the rest.</summary>
        private static BidiClass StrongOf(BidiClass type) => type switch
        {
            BidiClass.L => BidiClass.L,
            BidiClass.R or BidiClass.EN or BidiClass.AN => BidiClass.R,
            _ => BidiClass.ON,
        };

        /// <summary>N1 and N2.</summary>
        private void ResolveNeutrals(List<int> sequence, BidiClass start, BidiClass end)
        {
            BidiClass before = start;
            for (int k = 0; k < sequence.Count; k++)
            {
                BidiClass strong = StrongOf(_classes[sequence[k]]);
                if (strong != BidiClass.ON)
                {
                    before = strong;
                    continue;
                }

                int next = k;
                BidiClass after = end;
                for (; next < sequence.Count; next++)
                {
                    if (StrongOf(_classes[sequence[next]]) is var following && following != BidiClass.ON)
                    {
                        after = following;
                        break;
                    }
                }

                for (; k < next; k++)
                    _classes[sequence[k]] = before == after ? before : DirectionOf(_levels[sequence[k]]);

                k--;
            }
        }

        /// <summary>I1 and I2.</summary>
        private void ResolveImplicitLevels(List<int> sequence)
        {
            foreach (int i in sequence)
            {
                bool isOdd = (_levels[i] & 1) != 0;
                _levels[i] += _classes[i] switch
                {
                    BidiClass.R => (byte)(isOdd ? 0 : 1),
                    BidiClass.EN or BidiClass.AN => (byte)(isOdd ? 1 : 2),
                    _ => (byte)(isOdd ? 1 : 0),
                };
            }
        }

        /// <summary>
        /// L1, for tabs and the white space before them. And what X9 removed goes with the character before it, so that it
        /// comes between no two that belong together.
        /// </summary>
        private void Finish(BidiClass[] original)
        {
            for (int i = 0; i < _levels.Length; i++)
            {
                if (original[i] is BidiClass.BN or BidiClass.LRE or BidiClass.RLE or BidiClass.LRO or BidiClass.RLO or BidiClass.PDF)
                    _levels[i] = i > 0 ? _levels[i - 1] : _base;
            }

            bool isBeforeSeparator = false;
            for (int i = _levels.Length - 1; i >= 0; i--)
            {
                switch (original[i])
                {
                    case BidiClass.S or BidiClass.B:
                        isBeforeSeparator = true;
                        break;
                    case BidiClass.WS or BidiClass.LRI or BidiClass.RLI or BidiClass.FSI or BidiClass.PDI or BidiClass.BN
                        or BidiClass.LRE or BidiClass.RLE or BidiClass.LRO or BidiClass.RLO or BidiClass.PDF:
                        break;
                    default:
                        isBeforeSeparator = false;
                        break;
                }

                if (isBeforeSeparator)
                    _levels[i] = _base;
            }
        }
    }
}
