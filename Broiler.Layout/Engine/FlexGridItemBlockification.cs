using Broiler.CSS;
using System;
using System.Collections.Generic;

namespace Broiler.Layout.Engine;

/// <summary>
/// CSS Display 3 §2.7 <em>blockification</em>: a flex or grid container's in-flow children are
/// flex/grid items, and an item's computed <c>display</c> is its <em>blockified</em> display —
/// <c>inline</c> becomes <c>block</c>, <c>inline-block</c> becomes <c>block</c>,
/// <c>inline-table</c> becomes <c>table</c>, and so on.
/// </summary>
/// <remarks>
/// <para>
/// Nothing performed that step, and the consequence was not a mis-sized item but a missing one.
/// <see cref="CssBox.PerformLayout"/> routes a box down the block path only when it satisfies the
/// block predicate; a child that is still <c>display: inline</c> takes the else-branch, which
/// copies a sibling's position and returns without ever resolving a size. The flex pass then
/// arranges a zero-sized box. Every inline-level child of a flex container — the overwhelmingly
/// common case, since <c>&lt;a&gt;</c> and <c>&lt;span&gt;</c> are what toolbars are built out of —
/// therefore laid out as nothing at all.
/// </para>
/// <para>
/// On <c>www.mediawiki.org</c> that is the whole Vector 2022 header: the hamburger button, the
/// wordmark link, the search, language and appearance buttons and the account links are
/// <c>&lt;a&gt;</c>/<c>&lt;span&gt;</c> children of flex containers, so the header rendered empty
/// except for the parts that happened to be block-level already.
/// </para>
/// <para>
/// The pass runs with the other box fix-ups, before the inline/block corrections, so a blockified
/// item takes part in them as the block-level box it has become — in particular it no longer
/// looks like inline content that the block-inside-inline split should wrap.
/// </para>
/// </remarks>
internal static class FlexGridItemBlockification
{
    /// <summary>
    /// Blockifies the flex/grid items under <paramref name="root"/>. Idempotent: a tree whose
    /// items are already block-level is left untouched.
    /// </summary>
    internal static void Generate(CssBox root)
    {
        if (root == null)
            return;

        // The `display: contents` splice has to have happened before anything below reads a
        // child's display, because a box spliced in from a `contents` wrapper is a flex/grid item
        // of this container and has to be blockified as one. It is driven from here rather than
        // from its own line in `DomParser.PrepareCssTree` because that method is in the
        // Broiler.HTML submodule, which this session cannot push to — and this call is the first
        // thing the box fix-up sequence there runs, so the pass lands at exactly the point in the
        // pipeline it belongs at. Idempotent, so adding the direct call later is a no-op here.
        DisplayContentsBoxes.Generate(root);

        // The boxes of a ruby do not change after that. Idempotent, too.
        RubyBoxes.Generate(root);

        // Likewise driven from here rather than from `DomParser`, and for the same reason: the
        // <foreignObject> boxes the style pass hid with the rest of the SVG subtree are lifted back
        // out and placed before layout reads them. Idempotent, so a direct call added later is a
        // no-op. It runs after the `contents` splice so a foreign object spliced in from a wrapper
        // is placed too.
        SvgForeignObjectBoxes.Generate(root);

        Blockify(root);

        // Driven from here too, and it has to run exactly here: after blockification, which is what
        // makes an image that is a column flex item or a grid item block-level, and before the next
        // fix-up, `DomParser.CorrectImgBoxes`, rewrites every block-level image's display to inline
        // (see CssLayoutEngine.BlockLevelImageOf for why that is), and the width of some. Idempotent: it
        // only ever sets the two, so a later run over a tree whose images now read inline leaves them marked.
        MarkBlockLevelImages(root);
    }

    private static void MarkBlockLevelImages(CssBox box)
    {
        if (box is CssBoxImage image && image.Display == CssConstants.Block)
            (image.IsBlockLevel, image.DeclaredWidth) = (true, image.SpecifiedWidth);

        foreach (var child in box.Boxes)
            MarkBlockLevelImages(child);
    }

    private static void Blockify(CssBox box)
    {
        bool blockifiesChildren = IsFlexOrGridContainer(box.Display);

        if (blockifiesChildren)
            WrapTextRunsInAnonymousItems(box);

        for (int i = 0; i < box.Boxes.Count; i++)
        {
            CssBox child = box.Boxes[i];

            // Before anything below asks for its display, or the next fix-up, AnonymousTableBoxes, puts a table around it.
            child.LeaveOutTheTableOfAReplacedBox();

            if (blockifiesChildren && IsInFlowItem(child))
            {
                // CSS Flexbox §3 / CSS Grid §6: `float` and `clear` have no effect on an item.
                // Neutralising them here, before layout, is what makes the child an item at all:
                // a box left with `float: left` is taken out of flow by the block pass, so the
                // container sizes as though the item were not there.
                child.Float = CssConstants.None;
                child.Clear = CssConstants.None;
                child.Display = BlockifiedDisplay(child.Display);
            }
            else if (IsPartOfATable(child.Display) && (child.Float != CssConstants.None || CssBoxHelper.IsOutOfFlowPositioned(child)))
            {
                // Nor is a box that floats or is positioned part of a table (CSS 2.1 §9.7). Without one, a cell has no width: text
                // in it broke after every word, and an image with a percentage for its width was gone.
                child.Display = CssConstants.Block;
            }

            Blockify(child);
        }
    }

    private static bool IsFlexOrGridContainer(string display) =>
        display is "flex" or "inline-flex" or "grid" or "inline-grid";

    /// <summary>
    /// Whether <paramref name="box"/> is an in-flow item of a <em>row</em> flex container — a child
    /// this pass blockified, rather than a box that merely became block-level on its own.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Blockification runs before the box fix-ups, so an <c>&lt;img&gt;</c> item reaches them as
    /// <c>display: block</c> — and the fix-up for a block-level replaced element wraps it in an
    /// anonymous block, because that is how such a box is laid out here. For an item that wrapper is
    /// fatal rather than helpful: it becomes the flex item, so every size the flex algorithm
    /// resolves is applied to <em>it</em> and the image inside keeps whatever width it was declared
    /// with. A <c>&lt;img style="width:999px"&gt;</c> in a zero-width flex row could not shrink at
    /// all — not even with <c>min-width: 0</c>, which is the one spelling that always lets an item
    /// collapse — and simply overflowed its container, which is the shape of nearly every image in
    /// a flex row on the real web.
    /// </para>
    /// <para>
    /// A <em>column</em> container is deliberately not included. Its items are placed by ordinary
    /// block flow rather than by the arranging loop a row container runs, and block flow is what
    /// cannot position a block-level replaced box — which is why the wrapper exists at all. Without
    /// it a column container's image landed at the document origin, on top of whatever preceded the
    /// container. A row container arranges its items itself, so it needs no such help.
    /// </para>
    /// <para>
    /// This is the predicate that fix-up asks before wrapping. It lives here, with the pass that
    /// created the block display in the first place, so the two cannot disagree about what an item
    /// is.
    /// </para>
    /// </remarks>
    internal static bool IsRowFlexItem(CssBox box) =>
        box?.ParentBox is { } parent
        && parent.IsRowFlexContainer()
        && IsInFlowItem(box);

    /// <summary>
    /// Whether a replaced box that is about to be wrapped in an anonymous block — because it is a
    /// <em>column</em> flex item, which <see cref="IsRowFlexItem"/> deliberately does not exempt —
    /// must be made to fill that wrapper, because the item it becomes will be stretched across the
    /// flex line (CSS Flexbox §9.4 step 11).
    /// </summary>
    /// <remarks>
    /// <para>
    /// The wrapper is an implementation artifact: to the spec the replaced element <em>is</em> the
    /// flex item, and stretching it is what gives it its cross size. With the wrapper in between,
    /// the stretch lands on the wrapper and the image inside keeps an <c>auto</c> width — which for
    /// an inline replaced box with no intrinsic size means the 300×150 default object size. So
    /// <c>&lt;div style="display:flex;flex-direction:column"&gt;&lt;img&gt;</c> holding an SVG sized
    /// <c>100%</c> with a 2:1 <c>viewBox</c> painted a 300×150 rectangle where every browser paints
    /// one the full width of the container, its height derived through the ratio
    /// (<c>css-flexbox/aspect-ratio-intrinsic-size-007</c>).
    /// </para>
    /// <para>
    /// The conditions are §9.4 step 11's own, asked before layout: the item resolves to
    /// <c>stretch</c>, its cross size is <c>auto</c>, and neither cross-axis margin is <c>auto</c>.
    /// A container that aligns its items any other way leaves the wrapper to shrink-wrap, and
    /// filling it would then be circular. It is the same trade the auto-side-margin case in the
    /// wrapping fix-up already makes, and it lives here beside <see cref="IsRowFlexItem"/> so the
    /// two readings of "what is the item" cannot drift apart.
    /// </para>
    /// <para>
    /// <c>width: 100%</c> is a stand-in for the stretch, and not that itself: a percentage sizes the content box, and it is one
    /// of a container that can be as wide as its content. So layout knows such an image (<see cref="CssBoxImage.FillsItsBlock"/>).
    /// It fills the wrapper with its padding, its borders and its margins, and a container that is measured by its content is as
    /// wide as the image is without the percentage. Before that, images with padding or borders, and those in an
    /// <c>inline-flex</c> container, were not stretched.
    /// </para>
    /// </remarks>
    internal static bool IsStretchedColumnFlexItem(CssBox box)
    {
        if (box?.ParentBox is not { } parent)
            return false;

        if (parent.Display is not ("flex" or "inline-flex") || !parent.IsColumnFlexContainer() || !IsInFlowItem(box))
            return false;

        // `align-self: auto` defers to the container's `align-items`; `normal` behaves as
        // `stretch` for a flex item, and it is what an unstyled container has.
        var align = box.AlignSelf;
        if (string.IsNullOrEmpty(align) || align is "auto")
            align = parent.AlignItems;
        if (!(string.IsNullOrEmpty(align) || align is "normal" or "stretch"))
            return false;

        if (!string.IsNullOrEmpty(box.Width) && box.Width != CssConstants.Auto)
            return false;

        return box.MarginLeft != CssConstants.Auto && box.MarginRight != CssConstants.Auto;
    }

    /// <summary>
    /// CSS Flexbox §4 / CSS Grid §6: "each contiguous sequence of child text runs is wrapped in an
    /// anonymous block container flex item… However, if the entire sequence of child text runs
    /// contains only white space it is instead not rendered."
    /// </summary>
    /// <remarks>
    /// <para>
    /// A text run is not an element, so it carries no <c>display</c> for <see cref="Blockify"/> to
    /// blockify — and the inline/block correction that would ordinarily wrap it never reaches it
    /// either, because a flex/grid container's children are items rather than inline content. The
    /// run therefore stayed a display-less box, which <see cref="CssBox.PerformLayout"/> resolves
    /// no size for: text written directly inside a flex or grid container simply did not appear.
    /// </para>
    /// <para>
    /// duckduckgo.com's start page writes its search-mode chips that way —
    /// <c>&lt;span style="display:flex"&gt;&lt;button&gt;&lt;svg/&gt;&lt;/button&gt;Search&lt;/span&gt;</c>
    /// — so the icons rendered and the "Search" and "Ask AI" labels beside them did not.
    /// </para>
    /// <para>
    /// A white-space-only sequence is left unwrapped rather than deleted: it is not rendered either
    /// way (a display-less box lays out as nothing, and <c>CorrectTextBoxes</c> drops it a moment
    /// later), and leaving it in place keeps this pass from changing anything about a tree that has
    /// no real text run in a flex or grid container.
    /// </para>
    /// <para>
    /// A <c>&lt;br&gt;</c> breaks a line of the text it is in, and is part of the run, as in browsers. It ended the
    /// run, and was an item itself: <c>Hello&lt;br&gt;World</c> in a row was "Hello World", side by side. Between two
    /// elements, a <c>&lt;br&gt;</c> is a run of its own, one line tall.
    /// </para>
    /// </remarks>
    private static void WrapTextRunsInAnonymousItems(CssBox box)
    {
        if (!box.Boxes.Exists(IsRendered))
            return;

        // Rebuilt rather than spliced in place, for the reason AnonymousTableBoxes.WrapRuns is:
        // creating the wrapper appends it to this list, which is what puts it where the run began.
        var children = new List<CssBox>(box.Boxes);
        box.Boxes.Clear();

        List<CssBox> pending = [];

        void Flush()
        {
            if (pending.Count == 0)
                return;

            if (pending.Exists(IsRendered))
            {
                var wrapper = CssBoxHelper.CreateBox(box, box.BaseUrl);
                wrapper.Display = CssConstants.Block;

                foreach (var run in pending)
                    run.ParentBox = wrapper;
            }
            else
            {
                foreach (var run in pending)
                    run.ParentBox = box;
            }

            pending.Clear();
        }

        foreach (var child in children)
        {
            // A `display: none` child generates no box, and the run goes on after it.
            if (IsTextRun(child) || IsLineBreak(child) || child.Display == CssConstants.None)
            {
                pending.Add(child);
                continue;
            }

            Flush();
            child.ParentBox = box;
        }

        Flush();
    }

    /// <summary>
    /// Whether the box is one of the anonymous boxes the DOM→box walk makes for a run of text:
    /// no element of its own, no children, and text to show.
    /// </summary>
    private static bool IsTextRun(CssBox box) =>
        box.HtmlTag == null
        && box.Boxes.Count == 0
        && !box.Text.IsEmpty
        && box.Display != CssConstants.None;

    /// <summary>
    /// Whether the box is a <c>&lt;br&gt;</c>, or a <c>&lt;wbr&gt;</c>, which lets a line break. Neither is a box of its own.
    /// </summary>
    private static bool IsLineBreak(CssBox box) =>
        (box.IsBrElement || SoftWrapOpportunities.IsWordBreak(box)) && box.Display != CssConstants.None;

    /// <summary>Whether the box makes the run it is in an item: text to show, or a <c>&lt;br&gt;</c>.</summary>
    private static bool IsRendered(CssBox box) =>
        IsTextRun(box) ? !IsWhiteSpaceOnly(box) : box.IsBrElement && box.Display != CssConstants.None;

    private static bool IsWhiteSpaceOnly(CssBox box) =>
        box.Text.Span.IsWhiteSpace()
        && box.WhiteSpace != CssConstants.Pre
        && box.WhiteSpace != CssConstants.PreWrap
        && box.WhiteSpace != "pre-line"
        && box.WhiteSpace != "break-spaces";

    /// <summary>
    /// CSS Display 3 §2.7 / CSS Flexbox §4: only in-flow children become items. A
    /// <c>display: none</c> child generates no box, and an absolutely positioned one is not an
    /// item at all (it is blockified in its own right, by the out-of-flow rule, where it already
    /// is). A <c>display: contents</c> child is not a box either — its children are the items —
    /// so blockifying it would give the box a formatting role the spec says it does not have.
    /// <para>
    /// A <em>floated</em> child is in flow here, and deliberately so: CSS Flexbox §3 says
    /// <c>float</c> does not take a flex item out of flow, so it is an item like any other.
    /// </para>
    /// </summary>
    private static bool IsInFlowItem(CssBox child) =>
        child.Display != CssConstants.None
        && child.Display != "contents"
        && child.Position is not (CssConstants.Absolute or CssConstants.Fixed);

    /// <summary>
    /// The blockified equivalent of a computed <c>display</c>: the inline-level displays map to
    /// their block-level counterparts, the parts of a table to <c>block</c>, and everything else,
    /// a display that is block-level already, is returned unchanged.
    /// </summary>
    /// <remarks>
    /// An anonymous text run carries no display of its own. It is inline-level content, and the
    /// spec wraps such a run in an anonymous block; the engine's own inline/block correction does
    /// exactly that a moment later, so leaving the empty display alone lets that pass handle it
    /// rather than turning a text run into a block box with no text semantics.
    /// </remarks>
    private static string BlockifiedDisplay(string display) => display switch
    {
        CssConstants.Inline or CssConstants.InlineBlock or "flow-root" => CssConstants.Block,
        "inline-flex" => "flex",
        "inline-grid" => "grid",
        CssConstants.InlineTable => CssConstants.Table,
        _ when IsPartOfATable(display) => CssConstants.Block,
        // A list item stays a list item; blockification only changes the outer display type, and
        // `list-item` is already block-level on the outside.
        _ => display,
    };

    /// <summary>Whether a box with this <paramref name="display"/> is only there in a table: a cell, a row, a caption or a column.</summary>
    private static bool IsPartOfATable(string display) =>
        display == CssConstants.TableCell || AnonymousTableBoxes.IsProperTableChild(display);
}
