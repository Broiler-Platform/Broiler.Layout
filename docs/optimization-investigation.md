# Optimization investigation: simplicity, resource usage, structure

Date: 2026-12-21

## Scope and conclusion

This investigation looked for changes that would make `Broiler.Layout` simpler, cheaper
to run, or better structured. It describes the code at commit `1485245`, and source
locations are relative to `Broiler.Layout/` there. The bug fixes and the performance
changes have since been applied (see Progress).

There is room to improve in all three areas:

- **Resource usage.** Seven small changes (15 files, +265/−91 lines) make layout 1.4 to
  54 times faster on the larger benchmark documents, and the fragment tree 1.5 to 21
  times cheaper to allocate, with identical results. Most of the cost is one pattern: for
  each box, the engine looks again at everything before it, so time grows with the square
  of the document.
- **Correctness.** The work turned up six layout bugs. On 8,600 random layouts with
  floats, the engine placed something differently from Chromium in a third of them (2,890).
  With small fixes (4 files, +86/−50 lines) that falls to 7.
- **Structure.** Two things are kept in several hand-written copies that have drifted
  apart: the float scans (six) and the CSS property lists. The float scans are behind
  five of the six bugs.
- **Simplicity.** The best target is the test project, with about 160 copies of the same
  fake environment. Dead and duplicated code in the library is minor.

## Progress

| Step | State |
|---|---|
| 1. Layout bugs | Fixed in six commits, each with tests that fail without it. The WPT suite has not been run on them. |
| 2. Performance changes | Applied in seven commits. |
| 3–10 | Open. The new tests share `LayoutTestPage`, a first step for 7. |

## Ranked recommendations

| | Change | Gain | Size | State |
|---|---|---|---|---|
| 1 | Fix the six layout bugs | Correct results, and a safe base for the performance changes | 4 files, +86/−50 | Applied |
| 2 | Apply the seven performance changes | See the results table | 15 files, +265/−91 | Applied |
| 3 | One float context per block formatting context | Replaces six scans; removes the cause of five bugs | Medium | Design below |
| 4 | One table of CSS properties | Setter, getter and style copy can no longer disagree | Medium; a test alone is a good start | Design below |
| 5 | Check in the benchmark, the fuzzer and the Chromium comparison | A start on the baselines and fuzzing that the roadmap lists under "Resource hardening"; the comparison shows the bugs below, which the tests do not | About 600 lines, tests only | Written, not checked in |
| 6 | Stop keeping sizes from their first read | Results no longer depend on which code asks first | Small; four properties | Cause known |
| 7 | One shared test environment | About 3,000 fewer lines in the tests | Mechanical | Counted |
| 8 | Split the largest methods | Readability | Large, can be gradual | Counted |
| 9 | Compute the document extent in one pass | Removes two workarounds and one subtree walk per box | Small, but changes behaviour: needs the WPT suite | Idea |
| 10 | Group rarely set properties of `CssBox` | A large part of its 2.4 KB per box | Large | Size measured only |

## Layout bugs found

The engine was compared with Chromium on 8,600 random layouts and 15 hand-written cases:

| Layouts | Compared | Different before | Different after the fixes |
|---|---:|---:|---:|
| Floats without margins | 800 | 222 | 0 |
| Floats with margins, some negative | 1,600 | 1,094 | 0 |
| Floats with `clear`, half of them with margins | 1,600 | 804 | 0 |
| Floats, `clear`, `overflow: hidden` boxes and nested floats | 1,500 | 313 | 0 |
| Floats and `overflow: hidden` boxes of a set size | 3,000 | 357 | 0 |
| Rows of 100 to 250 floats and a few `overflow: hidden` boxes | 100 | 100 | 7 |
| Hand-written cases, some with text and line heights | 15 | 11 | 0 |

In each of the last 7, one `overflow: hidden` box is at the right height but in another gap
that also fits. Placed 5,000 px above the page, the 1,500 mixed layouts differed in 901
before, and in none after.

To look for side effects, 12,000 random pages were compared as well: nested blocks with
margins, padding and borders, and floats among inline content. Of these, 7,838 matched
Chromium in every box before, and 9,934 after. None that matched stopped matching. The
other 2,066 still differ for other reasons. In most of them, the first box to differ has
another height or width.

All 3,053 tests passed both before and after the fixes, so no test covered these cases. Some
examples, the first eight in a container 200 px wide:

| Case | Chromium | Engine before |
|---|---|---|
| Left floats 100×100, 100×50, 100×50: position of the third | (100, 50) | (0, 100) |
| Float with `margin-bottom: 20px` beside a 60 px one: position of the third | (100, 60) | (0, 70) |
| Float with `margin-top: 20px`, then one without: top of the second | y = 0 | y = 20 |
| Right float 140 px wide with `clear: right`, after one of 30×50: position | (60, 50) | (30, 50) |
| `overflow: hidden` box 30×60 after left floats 110×20, 110×50 and 80×30 | (110, 50) | (110, 0), over a float |
| `clear: both` after a 10 px `overflow: hidden` box that holds a 100 px float | y = 10 | y = 100 |
| `clear: both` after a `display: none` float | y = 0 | y = 100 |
| `clear: both` after a 100 px float, in a box at `top: -500px` | y = −400 | y = −500 |
| Text in an absolutely positioned box at `left: 0` that lies over a left float | x = 0 | x = 100 |
| Text in a float pulled over an earlier float by a negative margin (the "holy grail" column layout) | y = 0 | y = 100 |
| Three lines of 16 px text with `line-height: 150%`: position of the next block | y = 72 | y = 48 |

1. **Floats are placed by the wrong edges.** `ComputeStaticAndFloatPosition`
   (`Engine/CssBox.Layout.cs:1018`) compares border boxes where CSS2.1 §9.5.1 speaks of
   margin boxes: for overlap, for the room beside other floats, and for rule 6. A float
   that does not fit moves past the *lowest* float it overlaps (`:995`). It should move
   past the one that ends first and try again there, as `PlaceBesideFloats` (`:1502`)
   already does. A float with `clear` keeps the horizontal place it found before it moved
   down.
2. **`clear` sees floats it should not.** `CollectMaxFloatBottom`
   (`Engine/CssBoxHelper.cs:817`) descends into nested formatting contexts and counts
   `display: none` floats. `CollectFloatsInSubtree` (`:1099`) does neither.
3. **Outer floats shorten the lines of a formatting context's root.** `LineFloatBands.For`
   (`Engine/LineFloatBands.cs:54`) never asks whether the block establishes a formatting
   context itself (CSS2.1 §9.4.1).
4. **A percentage `line-height` resolves against the box's height.** `ActualLineHeight`
   (`Engine/CssBoxProperties.cs:2714`) passes `Size.Height` instead of the font size
   (CSS2.1 §10.8.1). The height is usually still 0 at the first read, so the lines get no
   leading at all. The published `Broiler.HTML.Orchestration` passes cascaded values on
   unconverted, so a stylesheet's `150%` should arrive here as written.
5. **A box with a set height is fitted beside floats as if it were one line high.** For
   `overflow: hidden` and similar boxes, the search for room uses
   `Math.Max(Size.Height, GetEmHeight())` (`Engine/CssBox.Layout.cs:1310`), where
   `Size.Height` is still 0. `TryGetDefiniteSpecifiedBorderBoxHeight` already gives the
   right height. The search also stops after 100 steps (`:1530`), which leaves the box on
   top of a longer row of floats.
6. **Above the top of the page, `clear` does nothing.** `GetMaxFloatBottom`
   (`Engine/CssBoxHelper.cs:769`) returns 0 for "no float to clear", and 0 is the top of the
   page. In content that a page hides above it, as with `top: -9999px`, a box with `clear`
   stays beside the floats.

The fixes change positions on purpose, so the WPT suite should run on them before a release.

## Performance: seven verified changes

### Results

Layout and `FragmentTreeBuilder.Build`, before → after all seven changes. Times are the
fastest of four alternating rounds; allocation is exact. The bug fixes do not change these
numbers.

| Document | Boxes | Layout, ms | Fragments, ms | Allocated, MB |
|---|---:|---:|---:|---:|
| 4,000 blocks with one line each | 8,003 | 1,466 → 27 (54×) | 32 → 23 | 56 → 29 |
| One float above 2,000 blocks | 6,004 | 615 → 29 (21×) | 22 → 16 | 35 → 19 |
| Article, 800 paragraphs with links | 6,724 | 305 → 36 (8.6×) | 54 → 22 | 112 → 30 |
| Ordered list, 1,600 items | 3,204 | 126 → 17 (7.2×) | 21 → 13 | 40 → 19 |
| Table, 400 rows of 8 cells | 6,805 | 90 → 43 (2.1×) | 35 → 24 | 55 → 32 |
| 400 rows of two floats and a clearing block | 2,003 | 49 → 19 (2.6×) | 8.3 → 5.2 | 49 → 9.1 |
| One paragraph of 2,000 spans | 6,004 | 43 → 13 (3.2×) | 20 → 14 | 28 → 16 |
| 400 flex cards | 4,103 | 40 → 27 (1.4×) | 20 → 13 | 41 → 21 |
| 400 floats beside paragraphs | 1,203 | 25 → 9.0 (2.8×) | 7.1 → 2.6 | 24 → 6.0 |
| Grid of 400 items | 2,004 | 16 → 9.5 (1.7×) | 11 → 4.6 | 28 → 9.9 |
| One `nowrap` line of 4,000 words | 5 | 8.5 → 0.44 (19×) | 2.5 → 0.09 | 7.4 → 0.5 |
| One paragraph of 8,000 words | 5 | 1.7 → 1.2 (1.5×) | 4.9 → 0.18 | 16 → 1.5 |

- **Small documents gain less.** Up to about 500 boxes, layout is 1.0 to 2.3 times
  faster. The fragment tree still allocates 1.5 to 5 times less.
- **Growth is the real difference.** Doubling the 2,000 blocks to 4,000 made layout 5.8
  times slower before, and 2.2 times after.
- **Held memory drops too.** The host keeps the fragment tree alive. For the 800-paragraph
  article it holds 53 MB before and 14.5 MB after, next to 25 MB for the laid-out boxes.
  The published `Broiler.HTML.Orchestration` also rebuilds the whole tree after each
  change of the text selection, so the build time is paid again on those repaints.

### The changes

1. **Skip subtrees without floats.** `CollectPrecedingFloatsInBfc`
   (`Engine/CssBoxHelper.cs:1012`) walks everything before a block to look for floats, for
   every block with lines, even in a document without any. One walk at the start of the
   root layout marks each box whose subtree holds no float, and the scans skip those:

   ```csharp
   internal static bool MarkFloatFreeSubtrees(CssBox box)
   {
       bool floatFree = box.Float == CssConstants.None;
       foreach (var child in box.Boxes)
           floatFree &= MarkFloatFreeSubtrees(child);
       return box.SubtreeIsFloatFree = floatFree;
   }
   ```

   The mark cannot go stale today: no box becomes a float during layout, and the published
   host only lays out the root. In Debug builds, an assertion checks each mark that is used.

2. **Build a line's rectangles from its words.** `BubbleRectangles`
   (`Engine/CssLayoutEngine.cs:2816`) walks every box of the block for each line, and
   every word of the line for each of those boxes. One pass over `line.Words`, grouped by
   owner box, does the same. `StrutOnlyInlineBoxes` (`:4230`, called three times per line)
   builds a set and a list that are nearly always empty, and can return early.

3. **Remember a box's index.** Finding the previous or next sibling is a
   `Boxes.IndexOf` each time (`Engine/LayoutBoxUtils.cs:79`, `:106`, `:125`, `:130` and
   `Engine/CssLayoutEngine.cs:3025`). Trying the last known index first makes it constant
   time, and falls back to the search if the boxes have moved.

4. **Share style snapshots.** `BuildLineFragment` (`IR/FragmentTreeBuilder.cs:423`) takes
   a new 960-byte `ComputedStyle` for every *word*. Words of one box follow each other and
   the snapshot is immutable, so they can share one. `Fragment.Style` and
   `InlineFragment.Style` (`IR/Fragment.cs:37`, `:138`) also default to
   `new ComputedStyle()`, about 816 bytes that every initializer replaces at once.

5. **Resolve only what a length needs.** `ParseLengthWithLineHeight`
   (`Engine/CssBoxProperties.cs:2887`) computes the box's line height and walks to the
   root for its line height, for every length. Only `lh`, `rlh` and functions such as
   `calc()` use them. `IsVerticalWritingMode` (`:2376`) trims and lower-cases a string on
   every size read; testing for `"horizontal-tb"` first avoids that.

6. **Collect only the floats that reach the box.** A float that ends above a block cannot
   affect it, but every float and block copies the list of all earlier ones, and
   `LineFloatBands.For` copies it again. `GetMaxFloatBottom` (`Engine/CssBoxHelper.cs:769`)
   fills a list only for a `Debug.WriteLine` that release builds do not contain. One
   layout of 400 rows of floats allocated 40 MB, and now allocates 4.8 MB.

7. **Let a word know its line.** `CssLineBox.ReportExistanceOf`
   (`Engine/CssLineBox.cs:141`) searches the whole line for each word it adds. In 726,105
   calls on random documents the word was never there already. A reference from the word to
   its line answers the question directly.

### Where the time went

Layout time in ms after each change, on top of those before it:

| Document | Before | +1 | +2 | +3 | +4 | +5 | +6, 7 |
|---|---:|---:|---:|---:|---:|---:|---:|
| 4,000 blocks | 1,466 | 65 | 62 | 36 | 36 | 26 | 27 |
| Article, 800 paragraphs | 305 | 49 | 40 | 38 | 41 | 42 | 36 |
| List, 1,600 items | 126 | 27 | 24 | 22 | 22 | 18 | 17 |
| Table, 400 rows | 90 | 56 | 44 | 41 | 43 | 37 | 43 |
| 2,000 spans | 43 | 50 | 14 | 14 | 14 | 14 | 13 |
| 400 flex cards | 40 | 46 | 39 | 37 | 38 | 27 | 27 |
| 400 rows of floats | 49 | 48 | 46 | 46 | 46 | 33 | 19 |
| `nowrap` line, 4,000 words | 8.5 | 7.6 | 7.3 | 7.2 | 7.3 | 7.2 | 0.44 |

Change 4 acts on the fragment tree and not on layout. Differences of a few ms between
neighbouring columns are noise. On the first four documents, change 1 alone gives most of
the gain, and it touches only two files.

## Structure

### One float context per block formatting context

Six pieces of code answer the same question, which floats matter here:
`CollectPrecedingFloatsInBfc`, `CollectMaxFloatBottom`, the placement loops in
`ComputeStaticAndFloatPosition` (`Engine/CssBox.Layout.cs:1018`), `PlaceBesideFloats`,
`LineFloatBands`, and `FindMaxDescendantFloatBottom` (`Engine/CssBox.Sizing.cs:1226`).
They differ in which floats they count, in whether margins belong to a float, in the
height they use, and in how far a box drops. Bugs 1, 2, 3, 5 and 6 are such differences.

The code's comments show the pattern. One in `PlaceBesideFloats` (`:1585`) describes the
main mistake of bug 1 as found and fixed there, but the copy that places floats still had
it. And the one on `EstablishesBfc` (`Engine/CssBoxHelper.cs:1058`) records that four
copies of that test had drifted apart until they were merged.

One object, owned by the box that establishes the formatting context, could hold its
floats in placement order and answer all of them: the free edges at a height, the next
float bottom, the clearance for a side, and the lowest top so far. If each entry also
keeps the lowest bottom up to that point, a query walking backwards can stop early, and
the scans disappear along with their cost. The part that needs care: the engine moves
boxes after placing them (`OffsetTop`) and lays blocks out more than once, and each time
the context has to move or drop the floats of that block.

### One table of CSS properties

`CssUtils.SetPropertyValue` (`Engine/CssUtils.cs:281`, a 655-line `switch`),
`GetPropertyValue` (`:24`) and `CssBoxProperties.InheritStyle`
(`Engine/CssBoxProperties.cs:3158`) each list the properties by hand:

- The setter accepts 214 names. The getter lacks 50 of them, among them `z-index`,
  `right`, `bottom`, `filter`, `text-transform` and `aspect-ratio`; six are shorthands. The
  published host uses the getter to resolve `inherit` on `::before` and `::after`, so
  `z-index: inherit` is dropped there.
- `InheritStyle(everything: true)` skips 51 of the 175 string properties, among them
  `ZIndex`, `Transform`, `UnicodeBidi`, `Zoom` and `Grid*`. Some omissions may be
  intended. One gap is visible: when a tall box is split across columns
  (`Engine/CssBox.MultiColumn.cs:390`), the pieces after the first keep its `opacity` but
  lose its `z-index` and `transform`.

A table with one row per property (name, get, set, inherited) would drive all three. A
cheap first step is a test that sets, reads back and clones every property, with a list
of intended exceptions. It would have reported all of the above.

### Sizes kept from their first read

`ActualHeight`, `ActualWidth`, `ActualLineHeight` and `ActualTextIndent`
(`Engine/CssBoxProperties.cs:1843`, `:1858`, `:2714`, `:2726`) are computed when first
read and then kept, although the box's `Size` they are resolved against still changes.
The result depends on which code happens to ask first. That was bug 4. It also makes
harmless cleanups risky: with bug 4 fixed, dropping one unneeded read of `ActualHeight`
still changed 3 of 4,000 random documents, because the early value had been kept.
Percentage paddings had the same problem and now resolve on every read, as the comment on
`ResolvePadding` explains. These four should follow.

### The largest methods

33 methods have a cyclomatic complexity above 25. The largest:

| Method | Complexity | What would help |
|---|---:|---|
| `CssUtils.SetPropertyValue` | 226 | The property table |
| `CssBox.ResolveBlockUsedWidth` | 144 | One shrink-to-fit helper: the same measuring sequence appears in six branches (`Engine/CssBox.Layout.cs:568`, `:633`, `:675`, `:730`, `:797`, `:837`) |
| `CssLayoutEngine.FlowBox` | 131 | One flow-state object: it takes 11 parameters, 5 of them `ref`, and `FlowInlineBlock` 13 |
| `CssBox.ComputeStaticAndFloatPosition` | 93 | The float context |

### Document extent in one pass

The end of `PerformLayoutImp` (`Engine/CssBox.Layout.cs:274`) raises
`LayoutEnvironment.ActualSize` for every box, wherever the box is at that moment. Passes
that move a box later leave their traces in it. `CssBoxGrid.cs:1090` saves and restores
the extent for that reason, and a comment near `CssBox.Layout.cs:1365` describes an extra
blank page it caused. The same code walks the box's whole subtree for its longest word
each time, which is 5 to 10% of layout in the profiles. Computing the extent once, after
the root's layout, would be simpler and cheaper. It can change results, so it needs the
WPT suite.

### Size of a `CssBox`

A new `CssBox` takes 2,464 bytes: 1,400 for references to 175 strings, 256 for five empty
collections, the rest for numbers and other fields. In the benchmark article a box differs
from a new one in at most 7 of the strings, although real pages will set more. Browsers
keep such properties in groups that boxes share until one changes. A smaller step is to
create the collections on first use.

## Simplicity

- **Tests:** 160 classes in 159 files implement `ILayoutEnvironment`. Ignoring white
  space, there are only 28 different bodies, and two of them account for 97 classes. One
  shared environment with a few settable values would replace about 3,000 of 3,600 lines.
- **Small cleanups:** 24 unused `using` directives, 6 methods that can be `static`, 12
  broken `cref`s, and 8 `<param>` tags for parameters that no longer exist
  (`Engine/CssBox.Geometry.cs:44`). `eng/Broiler.Packaging.props` suppresses the
  documentation warnings, so nothing reports the last two.
- **Unused members:** `BoxTreeVisitor` (whole file), `CssBox.OffsetRectangle`,
  `DocumentRoot.Pin`, `LayoutWorkTrace.InScope`, `CssBoxProperties.IsRounded` and
  `SetAllBorders`, `LineFloatBands.Empty`, `SvgRenderer.AddShape`. The library, its tests
  and the four published friend assemblies do not use them. The unpublished friends were
  not checked.
- **Configuration:** `Directory.Packages.props:12` pins `xunit`, which no project
  references. The test-count floor in `eng/run-tests.ps1` is 1,200, against 3,053 tests.
  The README's friend table lacks `Broiler.HTML.Image` and
  `Broiler.Render.Stage.Benchmarks`.

## Not worth doing

- **Removing duplicated code for its own sake.** Exact clones make up 1.1% of the library.
  The duplication that hurts is the drifted kind described above.
- **Remembering each box's longest word** to avoid the subtree walk per box. It was tried:
  it gains 5 to 10%, and must be invalidated in at least five places where word sizes
  change. The fuzzer found two that had been missed. Computing the extent once is better.
- **Acting on `dotnet-trace` CPU samples alone.** They blamed `Array.Copy` and hashing for
  up to 60% of the time, because samples are only taken at safepoints. Linux `perf`, and
  the measured effect of each change, showed other causes.

## How this was checked

The seven performance changes, compared with the bug fixes alone:

- All tests pass after every commit, 3,124 of them after the last, with no build warnings.
- 24 benchmark documents at two sizes, each laid out twice: identical geometry and
  fragments.
- 10,000 random documents with floats, tables, flex, grid, positioned and vertical
  content, each laid out, laid out again, and laid out once more after changing some
  boxes: every box, word, line, fragment and style property is identical.

Without the bug fixes, change 5 alters a few documents with a percentage `line-height` (2
of 3,000 at the first layout, 40 after a change), because the result of bug 4 depends on
when the value is first read. That is one reason the fixes went first.

Not covered:

- Real pages and the WPT suite. The benchmark documents are synthetic, and their font
  metrics are cheap and fixed, so text measuring and painting are not in the times.
- Friend assemblies that are not published: `Broiler.HTML`, `Broiler.DevConsole` and its
  tests, `Broiler.Cli.Tests`, `Broiler.Wpt`, and `Broiler.Render.Stage.Benchmarks`.
- What the published host does was read from its decompiled packages, not run.

Cost that remains after the changes: nested column flex containers measure their items
again on every level (71 intrinsic visits per box at depth 20), and so do nested grids
(50) and, less so, tables (17).

## Suggested next steps

1. Run the WPT suite on the bug fixes.
2. Check in the benchmark, the fuzzer and the Chromium comparison, and go on from the pages
   that still differ.
3. Add the property round-trip test, and move the other tests to the shared test page.
4. Introduce the float context, then the property table, with the fuzzer as a safety net.
5. Move the document extent to one pass once the WPT suite can judge it.
