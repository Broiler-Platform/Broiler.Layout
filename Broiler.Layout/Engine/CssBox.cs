using System.Diagnostics.CodeAnalysis;
using Broiler.CSS;
using Broiler.Graphics;
using Broiler.Graphics.Color;
using Broiler.Graphics.Text;
using Broiler.Layout.Diagnostics;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Threading;


namespace Broiler.Layout.Engine;

internal partial class CssBox : CssBoxProperties, IDisposable
{
    private CssBox? _parentBox;
    protected object _htmlContainer = null!;
    private ILayoutEnvironment _layoutEnvironment = null!;
    private ReadOnlyMemory<char> _text;

    internal bool _tableFixed;

    /// <summary>
    /// RF-BRIDGE-1b Track 3.2: for a nested-viewport-root box
    /// (<see cref="IsNestedViewportRoot"/>), the frame content-box size (the
    /// sub-viewport dimensions). Stored explicitly because the box's used
    /// <see cref="Size"/> is transiently 0 while its own subtree lays out
    /// (block heights resolve bottom-up, after out-of-flow descendants are placed),
    /// so a fixed descendant reading <c>Size.Height</c> for its viewport basis would
    /// see 0. The origin is the live <see cref="Location"/>, the frame content origin.
    /// </summary>
    internal SizeF NestedViewportSize;

    /// <summary>
    /// The canonical <see cref="Dom.DomElement"/> this box was built from,
    /// when the box tree was generated from a <see cref="Dom.DomDocument"/>
    /// (the <c>SetDocument</c> path). <c>null</c> on the legacy HTML-string parse path.
    /// Phase 5 uses this to run the shared <c>Broiler.CSS.Dom</c> cascade on the
    /// canonical element and project the result onto this box.
    /// </summary>
    internal Dom.DomElement? SourceElement { get; set; }

    /// <summary>
    /// When the block-inside-inline correction (CSS2.1 §9.2.1.1) splits a
    /// positioned inline element into sibling anonymous blocks, the hoisted
    /// blocks lose their parent–child relationship with the positioned
    /// inline in the box tree.  This field links back to the original
    /// positioned ancestor so that <see cref="FindPositionedContainingBlock"/>
    /// can still find it.
    /// </summary>
    internal CssBox? SplitPositionedAncestor { get; set; }

    /// <summary>
    /// RF-BRIDGE-1b Track 3.2: marks a materialised nested-browsing-context root
    /// (the <c>#subdoc-root</c> box of an <c>&lt;iframe&gt;</c>/<c>&lt;object&gt;</c>
    /// sub-document, positioned and sized to its frame's content box by
    /// <see cref="LayoutSubdocument"/>). Such a box acts as the <em>sub-viewport</em>
    /// (initial containing block) for its subtree: a <c>position:fixed</c> descendant
    /// anchors to it, and an absolutely-positioned descendant with no positioned
    /// ancestor resolves against it, rather than against the top-level viewport.
    /// Only ever set on boxes that exist in the shared-geometry render document (never
    /// in the paint document), so it cannot affect the top-level document layout or
    /// painting.
    /// </summary>
    internal bool IsNestedViewportRoot { get; set; }

    /// <summary>
    /// RF-BRIDGE-1b / HtmlBridge Phase 4 (P4.4b): marks the box that roots a nested
    /// browsing context (the sub-viewport of an <c>&lt;iframe&gt;</c>/<c>&lt;object&gt;</c>/
    /// <c>&lt;frame&gt;</c> sub-document). <see cref="LayoutNestedBrowsingContexts"/> keys off
    /// this flag — set by the DOM→box builder — instead of a <c>#subdoc-root</c> fake tag name,
    /// so the sub-document can be projected either from an in-tree materialised subtree (legacy)
    /// or synthesised from a referenced content <see cref="Dom.DomDocument"/> (Phase 4 sever).
    /// The box is placed and sized to its frame's content box by <see cref="LayoutSubdocument"/>,
    /// which also promotes it to an <see cref="IsNestedViewportRoot"/> sub-viewport.
    /// </summary>
    internal bool IsNestedBrowsingContextRoot { get; set; }

    /// <summary>
    /// When the block-inside-inline correction splits a positioned inline
    /// element, the original box loses its children to anonymous "left" and
    /// "right" copies.  This list tracks those copies so that
    /// <see cref="GetBoxOfPieces"/> can compute the box from the first of
    /// them to the last, and not that of the (now-empty) original.
    /// Only populated on the original box that serves as
    /// <see cref="SplitPositionedAncestor"/> for hoisted descendants.
    /// </summary>
    internal List<CssBox>? SplitFragments { get; private set; }

    /// <summary>
    /// The box of the positioned inline element that this one is a fragment of (<see cref="SplitFragments"/>),
    /// or null for the only box of an element.
    /// </summary>
    internal CssBox? SplitFrom { get; private set; }

    /// <summary>
    /// Register a box as a fragment of this positioned inline that was
    /// created during the block-inside-inline split.
    /// </summary>
    internal void AddSplitFragment(CssBox fragment)
    {
        SplitFragments ??= [];
        SplitFragments.Add(fragment);
        fragment.SplitFrom = this;
    }

    /// <summary>
    /// Gives this box of a broken inline element <paramref name="parent"/> as its parent, without being among the boxes of that, and
    /// <paramref name="fragments"/> in place of the ones it has (<see cref="BrokenInlineBoxes"/>).
    /// </summary>
    internal void ReturnToTree(CssBox parent, IEnumerable<CssBox> fragments)
    {
        _parentBox = parent;
        SplitFragments = null;

        foreach (var fragment in fragments)
            AddSplitFragment(fragment);
    }

    protected bool _wordsSizeMeasured;
    private CssBox? _listItemBox;

    /// <summary>
    /// The generated list-item marker box (bullet / number glyph) for a
    /// <c>display:list-item</c> element, laid out by <see cref="CreateListItemBox"/>.
    /// Exposed so the fragment builder can emit it into the paint tree — the marker
    /// is not a member of <see cref="Boxes"/>, so it is otherwise never painted.
    /// <see langword="null"/> when the element is not a list item or its
    /// <c>list-style-type</c> is <c>none</c>.
    /// </summary>
    internal CssBox? ListItemMarkerBox => _listItemBox;
    private List<ILayoutImageLoader?>? _backgroundImageLoadHandlers;
    private bool _backgroundImagesInitialized;

    /// <summary>
    /// Background-layer completions the image prefetch (multithreading item #8) captured on a worker,
    /// waiting to be applied on the layout thread. Null on every box the prefetch did not claim, which
    /// is every box when the prefetch is off.
    /// </summary>
    private List<DeferredImageLoad>? _deferredBackgroundLoads;

    internal Dictionary<string, string> CustomProperties { get; } = new(StringComparer.OrdinalIgnoreCase);

    internal void SetCustomProperty(string propertyName, string? value)
    {
        if (string.IsNullOrEmpty(propertyName))
            return;

        if (value == null)
        {
            CustomProperties.Remove(propertyName);
            return;
        }

        var trimmed = value.Trim();
        if (string.Equals(trimmed, "initial", StringComparison.OrdinalIgnoreCase))
        {
            CustomProperties[propertyName] = InvalidCustomPropertySentinel;
            return;
        }

        if (string.Equals(trimmed, "inherit", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(trimmed, "unset", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(trimmed, "revert", StringComparison.OrdinalIgnoreCase))
        {
            CustomProperties.Remove(propertyName);
            return;
        }

        CustomProperties[propertyName] = value;
    }

    /// <summary>
    /// Returns the loaded background image handle, or null if no background image is loaded.
    /// Used by <c>FragmentTreeBuilder</c> to capture background images for the new paint path.
    /// </summary>
    internal object? LoadedBackgroundImage
    {
        get
        {
            if (_backgroundImageLoadHandlers == null || _backgroundImageLoadHandlers.Count == 0)
                return null;

            if (_backgroundImageLoadHandlers.Count == 1)
                return _backgroundImageLoadHandlers[0]?.Image;

            var layers = new object?[_backgroundImageLoadHandlers.Count];
            bool hasImage = false;

            for (int i = 0; i < _backgroundImageLoadHandlers.Count; i++)
            {
                var image = _backgroundImageLoadHandlers[i]?.Image;
                layers[i] = image;
                hasImage |= image != null;
            }

            return hasImage ? layers : null;
        }
    }

    public CssBox(CssBox? parentBox, HtmlTag? tag, Uri baseUrl)
    {
        if (parentBox != null)
        {
            _parentBox = parentBox;
            _siblingIndex = parentBox.Boxes.Count;
            parentBox.Boxes.Add(this);
        }

        HtmlTag = tag;
        IsRootElement = string.Equals(tag?.Name, "html", StringComparison.OrdinalIgnoreCase);
        IsBody = string.Equals(tag?.Name, "body", StringComparison.OrdinalIgnoreCase);
        IsSvg = string.Equals(tag?.Name, "svg", StringComparison.OrdinalIgnoreCase);
        IsFrameOrVideo = string.Equals(tag?.Name, "iframe", StringComparison.OrdinalIgnoreCase)
            || string.Equals(tag?.Name, "video", StringComparison.OrdinalIgnoreCase);
        BaseUrl = baseUrl;

        // Browsers' default style has `table, button { box-sizing: border-box }`, which the host's lacks: the sizes
        // of a <table> count its border and padding unless its own style says otherwise, and those of
        // another box with `display: table` do not. A button with `width: 100%` reached out of what it is in.
        if (string.Equals(tag?.Name, "table", StringComparison.OrdinalIgnoreCase) || IsButton)
            BoxSizing = "border-box";
    }

    /// <summary>
    /// Opaque host-container handle (the renderer's <c>IHtmlContainerInt</c>),
    /// kept as the box→container link for renderer/serialization code that reads
    /// it externally (cast back to the concrete type). Layout itself no longer
    /// uses it — host services flow through <see cref="LayoutEnvironment"/>.
    /// Typed as <see cref="object"/> so layout stays free of the renderer's
    /// container interface (roadmap §4, Phase 4).
    /// </summary>
    internal object ContainerInt
    {
        get { return _htmlContainer ??= _parentBox?.ContainerInt!; }
        set { _htmlContainer = value; }
    }

    private bool? _documentQuirksMode;

    /// <summary>
    /// Whether the document being laid out is in quirks mode. Captured once —
    /// from <see cref="Dom.DocumentModeContext"/>, which the HTML parser publishes
    /// on the parse thread — onto the tree root the first time layout consults it,
    /// then read from the root by every box. Caching on the root makes the value
    /// survive re-layout passes (which may run on a different thread, where the
    /// thread-local would have reset) without threading it through the box builder.
    /// </summary>
    internal bool DocumentQuirksMode
    {
        get
        {
            var root = this;

            while (root._parentBox != null)
                root = root._parentBox;

            root._documentQuirksMode ??= DocumentModeContext.CurrentQuirksMode;
            return root._documentQuirksMode.Value;
        }
    }

    /// <summary>
    /// Host-injected layout environment (see <see cref="ILayoutEnvironment"/>),
    /// resolved up the box tree like <see cref="ContainerInt"/>. Set on the root
    /// box at the start of each layout pass; supplies the initial-containing-block
    /// inputs (<see cref="ILayoutEnvironment.ViewportSize"/>,
    /// <see cref="ILayoutEnvironment.RootLocation"/>) and the
    /// <see cref="ILayoutEnvironment.ActualSize"/> output that layout reads/writes
    /// outside the <c>g</c>-threaded methods (roadmap §5, Phase 3).
    /// </summary>
    internal ILayoutEnvironment LayoutEnvironment
    {
        get { return _layoutEnvironment ??= _parentBox?.LayoutEnvironment!; }
        set { _layoutEnvironment = value; }
    }

    public CssBox? ParentBox
    {
        get { return _parentBox; }
        set
        {
            _parentBox?.Boxes.Remove(this);
            _parentBox = value;

            if (value != null)
                value.Boxes.Add(this);
        }
    }

    public List<CssBox> Boxes { get; } = [];

    private int _siblingIndex;

    /// <summary>
    /// This box's place among its parent's boxes, or -1. The place last found is tried first, and
    /// searched for again only where the boxes have moved since.
    /// </summary>
    internal int SiblingIndex
    {
        get
        {
            if (_parentBox is not { } parent)
                return -1;

            var siblings = parent.Boxes;
            if ((uint)_siblingIndex >= (uint)siblings.Count || !ReferenceEquals(siblings[_siblingIndex], this))
                _siblingIndex = siblings.IndexOf(this);

            return _siblingIndex;
        }
    }

    /// <summary>
    /// Whether this box's subtree, itself included, is known to hold no float, so that the searches
    /// for floats can pass it over.
    /// </summary>
    /// <remarks>
    /// Found for the whole tree at the start of the root's layout. After that, until the next one,
    /// no box in a marked subtree may become a float, and no float may move into one.
    /// </remarks>
    internal bool SubtreeIsFloatFree { get; set; }

    public override bool AvoidGeometryAntialias => LayoutEnvironment?.AvoidGeometryAntialias ?? false;

    protected override bool TryGetCustomPropertyValue(string propertyName, [NotNullWhen(true)] out string? value)
    {
        if (CustomProperties.TryGetValue(propertyName, out value))
            return true;

        if (ParentBox != null)
            return ParentBox.TryGetCustomPropertyValue(propertyName, out value);

        value = null;
        return false;
    }

    public bool IsBrElement => HtmlTag != null && HtmlTag.Name.Equals("br", StringComparison.InvariantCultureIgnoreCase);

    // An inline table is inline-level too (CSS 2.1 §17.2): it was left out, so a block holding one
    // took the block path, which wrapped the text around it in anonymous blocks and put the table
    // on a line of its own.
    public bool IsInline => (Display == CssConstants.Inline || Display == CssConstants.InlineBlock
        || Display == "inline-flex" || Display == "inline-grid" || Display == CssConstants.InlineTable) && !IsBrElement;
    
    // CSS Display 3 §2.5: `flow-root` is block-level (its <display-outside> is
    // `block`); the keyword only changes the <display-inside> to "block container
    // that establishes a new BFC". Everything block layout does applies to it
    // unchanged, so it belongs in this predicate — omitting it left such a box
    // neither block nor inline, and it laid out and painted nothing at all.
    public bool IsBlock => Display == CssConstants.Block || Display == "flex"
        || Display == "grid" || Display == "flow-root";
    
    public virtual bool IsClickable
    {
        get
        {
            if (HtmlTag == null)
                return false;

            // An <a> is a link when it has an href (HTML §4.6.1), whatever else it carries. Asking for
            // no id instead, the rule for an old page's named anchor, made every link with an id
            // unclickable and every placeholder <a> without one a link to its own page.
            if (HtmlTag.Name == HtmlConstants.A && HtmlTag.HasAttribute(HtmlConstants.Href))
                return true;

            // <button> elements
            if (HtmlTag.Name.Equals("button", StringComparison.OrdinalIgnoreCase))
                return true;

            // <input type="submit|button|reset"> elements
            if (HtmlTag.Name.Equals("input", StringComparison.OrdinalIgnoreCase))
            {
                var inputType = HtmlTag.TryGetAttribute("type")?.ToLowerInvariant() ?? "text";
                if (inputType is "submit" or "button" or "reset")
                    return true;
            }

            return false;
        }
    }

    public virtual bool IsFixed
    {
        get
        {
            if (Position == CssConstants.Fixed)
                return true;

            if (ParentBox == null)
                return false;

            CssBox parent = this;

            while (!(parent.ParentBox == null || parent == parent.ParentBox))
            {
                parent = parent.ParentBox;

                if (parent.Position == CssConstants.Fixed)
                    return true;
            }

            return false;
        }
    }

    public virtual string HrefLink => GetAttribute(HtmlConstants.Href);

    public HtmlTag? HtmlTag { get; }

    /// <summary>Whether this is the root element's box (see <see cref="CssBoxHelper.IsRootElement"/>).</summary>
    internal bool IsRootElement { get; }

    /// <summary>Whether this is the box of a <c>&lt;body&gt;</c>.</summary>
    private bool IsBody { get; }

    /// <summary>Whether this is the box of an <c>&lt;svg&gt;</c>.</summary>
    private bool IsSvg { get; }

    /// <summary>Whether this is the box of an <c>&lt;iframe&gt;</c> or a <c>&lt;video&gt;</c>.</summary>
    private bool IsFrameOrVideo { get; }

    public bool IsImage => Words.Count == 1 && Words[0].IsImage;

    /// <summary>
    /// Whether this is the box of an inline, non-replaced element — a <c>display: inline</c> box
    /// that is neither an image nor a <c>&lt;br&gt;</c> — whose vertical padding and border CSS2.1
    /// §10.6.1 keeps out of its line: they "start at the top and bottom of the content area, and
    /// [have] nothing to do with the 'line-height'".
    /// </summary>
    /// <remarks>
    /// Such a box's rectangle on a line is the extent of the words inside it grown by its vertical
    /// padding and border, and by those of the inline boxes it holds (see
    /// <see cref="CssLineBox.UpdateRectangle"/>). Line layout measures a line by its words and by
    /// the atomic inline-level boxes on it instead: those rectangles are what paint and script
    /// read.
    /// </remarks>
    internal bool IsInlineNonReplaced => Display == CssConstants.Inline && !IsImage && !IsBrElement;

    /// <summary>
    /// Whether this <c>inline-block</c>'s baseline is its bottom margin edge rather than the
    /// baseline of a line box inside it — CSS2.1 §10.8.1.
    /// </summary>
    /// <remarks>
    /// The spec gives an <c>inline-block</c> the baseline of its <em>last in-flow line box</em>,
    /// and falls back to the bottom margin edge in two cases: it has no in-flow line box, or its
    /// <c>overflow</c> is not <c>visible</c>, for which browsers have it that it scrolls along the
    /// y axis. Both are common and neither was modelled — an empty
    /// <c>inline-block</c> and an inline <c>&lt;svg&gt;</c> (which the parser gives
    /// <c>overflow: hidden</c>) were left at the top of the line instead of standing on its
    /// baseline, so two of different heights came out top-aligned rather than bottom-aligned.
    /// <para>
    /// An <c>inline-block</c> that does have line boxes and does not scroll is not covered: its
    /// baseline is its last line's, which <see cref="CssLayoutEngine.LastLineBaseline"/> finds.
    /// </para>
    /// <para>
    /// An inline flex or grid container takes its baseline from its first item (<see
    /// cref="CssLayoutEngine.FlexOrGridBaseline"/>), whatever its <c>overflow</c>, and has none
    /// when it has no item; its bottom margin edge stands in for it then, as for an inline-block.
    /// </para>
    /// </remarks>
    internal bool UsesBottomMarginEdgeBaseline =>
        (Display == CssConstants.InlineBlock
            && (IsScrolled(OverflowY)
                || (!HasInFlowLineContent(this) && CssLayoutEngine.LastEmptyLineBaseline(this) == null)))
        || (Display is "inline-flex" or "inline-grid" && CssLayoutEngine.FirstFlexOrGridItem(this) == null);

    /// <summary>
    /// Whether the baseline of this box is its bottom border edge where that of another one is its
    /// bottom margin edge (<see cref="UsesBottomMarginEdgeBaseline"/>): whether it is a checkbox or a
    /// radio button that the browser draws.
    /// </summary>
    /// <remarks>
    /// So browsers have it, and the box's bottom margin is below the line it stands on. A checkbox
    /// has one of 3px by default, stood as much higher than its label, and made the line as much
    /// taller. One with <c>appearance: none</c>, which the page draws, is as any other box.
    /// </remarks>
    internal bool HasBorderEdgeBaseline =>
        string.Equals(HtmlTag?.Name, "input", StringComparison.OrdinalIgnoreCase)
        && HtmlTag!.TryGetAttribute("type") is { } type
        && (type.Equals("checkbox", StringComparison.OrdinalIgnoreCase)
            || type.Equals("radio", StringComparison.OrdinalIgnoreCase))
        && !Appearance.Trim().Equals(CssConstants.None, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// How far below the bottom of this box its baseline is, where nothing in the box has one
    /// (<see cref="UsesBottomMarginEdgeBaseline"/>).
    /// </summary>
    internal double MarginAboveBaseline => HasBorderEdgeBaseline ? 0 : ActualMarginBottom;

    /// <summary>
    /// Whether <paramref name="box"/> lays any text out in a line box of its own or of an in-flow
    /// descendant — the "has in-flow line boxes" side of CSS2.1 §10.8.1's inline-block baseline.
    /// </summary>
    /// <remarks>
    /// It asks for a line box carrying a <em>word</em> rather than for
    /// <c>LineBoxes.Count == 0</c>, because an empty <c>inline-block</c> is still given one line
    /// box here — for its strut — so the count is never zero and the spec's own test never fired.
    /// The walk skips out-of-flow and undisplayed children, which contribute no line box to the
    /// box they are written in.
    /// </remarks>
    private static bool HasInFlowLineContent(CssBox box)
    {
        // Words the box holds itself are laid out on its parent's line, as a ::before with
        // display: inline-block has its text.
        if (box.Words.Count > 0 && !box.IsImage)
            return true;

        foreach (var line in box.LineBoxes)
        {
            if (line.Words.Count > 0)
                return true;
        }

        foreach (var child in box.Boxes)
        {
            // A table's lines are its cells', not the inline-block's (see
            // CssLayoutEngine.LastLineBaseline).
            if (child.Display == CssConstants.None
                || child.Display == CssConstants.Table
                || child.Position == CssConstants.Absolute
                || child.Position == CssConstants.Fixed)
            {
                continue;
            }

            if (HasInFlowLineContent(child))
                return true;
        }

        return false;
    }

    public ReadOnlyMemory<char> Text
    {
        get { return _text; }
        set
        {
            _text = value;
            _unturnedWords = null;
            Words.Clear();
        }
    }

    internal List<CssLineBox> LineBoxes { get; } = [];

    internal Dictionary<CssLineBox, RectangleF> Rectangles { get; } = [];

    internal List<CssRect> Words { get; } = [];

    internal CssRect FirstWord => Words[0];

    internal CssLineBox? FirstHostingLineBox { get; set; }

    internal CssLineBox? LastHostingLineBox { get; set; }

    /// <summary>
    /// The floats that shorten this block's line boxes, recorded by
    /// <see cref="CssLayoutEngine.CreateLineBoxes"/> for the pass it is running so that every
    /// line it flows can consult the same geometry. Null on a box that has not flowed lines.
    /// </summary>
    internal LineFloatBands? LineFloatBands { get; set; }

    /// <summary>
    /// How tall this block's lines came out before, where it has laid them out again beside the floats
    /// among them (<see cref="LayOutFloatedChildren"/>). Null in its first layout of them.
    /// </summary>
    internal SettledLineHeights? SettledLineHeights { get; set; }

    internal Uri BaseUrl { get; set; }

    private static long _layoutPasses;
    [ThreadStatic] private static long _layoutPass;
    [ThreadStatic] private static int _layoutDepth;

    /// <summary>
    /// The number of the layout in progress on this thread, the same for every box that is laid out in it, and
    /// not that of any other layout, on any thread. What is in a box does not change during one.
    /// </summary>
    private static long LayoutPass => _layoutPass;

    /// <summary>
    /// The box that the layout in progress on this thread is of: the root of a page, or that of the document in a
    /// frame, which is laid out by itself once the page is (<see cref="LayoutSubdocument"/>). No box around it is
    /// laid out again after.
    /// </summary>
    [ThreadStatic] private static CssBox? _layoutRoot;

    public void PerformLayout(ILayoutEnvironment g)
    {
        if (WaitsForItsInline())
            return;

        if (_layoutDepth++ == 0)
        {
            _layoutPass = Interlocked.Increment(ref _layoutPasses);
            _layoutRoot = this;
        }

        try
        {
            // Multithreading item #8: a document's images are loaded and decoded one at a time,
            // inline, at whichever MeasureWordsSize first reaches each of them. Issue them all here
            // instead, concurrently, and join before any measurement happens — so the pass below
            // finds every image already loaded and does exactly what it did before. At the root
            // only: a nested layout (a table cell re-measuring, a subdocument) shares this
            // document's boxes, and re-walking them would find nothing pending but pay for the walk.
            if (ParentBox == null)
            {
                _pageLayout = new object();

                PrefetchDocumentImages(this, g);

                // The quirks-mode "tables inherit color from body" rule, which needs the whole
                // cascaded tree to answer — the body it names is the document's, and a table can
                // sit outside it or even before it. Root only, and a no-op in standards mode or
                // with no table in the document. See TablesInheritColorFromBodyQuirk.
                TablesInheritColorFromBodyQuirk.Apply(this);

                // The anonymous blocks the parser leaves out, around text beside a block in an
                // inline-block or anywhere inside an inline-level box, and the rows and cells that
                // tables lack. Before anything is measured, so every intrinsic width sees the same
                // tree; a no-op once they are there.
                AnonymousBlockBoxes.Generate(this);

                // Every block with lines looks for the floats before it. In most documents most
                // subtrees have none, and marking those once saves walking them for each block.
                CssBoxHelper.MarkFloatFreeSubtrees(this);
            }

            // PROTOTYPE (BROILER_VERTICAL_FLOW): a vertical-writing-mode rotation
            // root lays its whole subtree out in a logical (horizontal) frame.
            // While that frame layout runs, a transposed box's physical
            // border/padding insets are read as LOGICAL (frame) insets so they
            // land on the correct axis after the rotation swaps width↔height
            // (PushVerticalFrameLayout / UsesLogicalFrameInsets). The flag is
            // cleared before the rotation and the later paint pass, which read
            // the box's authored physical borders.
            bool isVerticalRoot = VerticalFlowPrototype.Enabled
                && IsVerticalWritingMode(WritingMode)
                && (ParentBox == null || !IsVerticalWritingMode(ParentBox.WritingMode));

            if (isVerticalRoot)
                PushVerticalFrameLayout();

            try
            {
                PerformLayoutImp(g);
            }
            finally
            {
                if (isVerticalRoot)
                    PopVerticalFrameLayout();
            }

            // Once a vertical-writing-mode root and its whole subtree have been
            // laid out in the logical (horizontal) frame, rotate the result into
            // physical space.
            if (isVerticalRoot)
            {
                ApplyVerticalWritingModeFlow();
            }

            // RF-BRIDGE-1b Track 3.2: after the main document is laid out, lay out any
            // materialised nested browsing contexts (an <iframe>/<object>/<frame> whose
            // sub-document DOM is present as a #subdoc-root subtree, as it is on the
            // shared-geometry render document). Each subtree is placed at its frame's
            // content-box origin and sized to the content box, so a subframe element
            // reports real geometry composed into the main coordinate frame. This runs
            // only at the document root and only touches #subdoc-root subtrees, which are
            // absent from the paint document (that serialises the sub-document into the
            // frame's srcdoc and rasterises it separately), so it cannot affect painting.
            if (ParentBox == null)
                LayoutNestedBrowsingContexts(this, g);

            // Phase 5 item 3 (P5.8c): native CSS anchor-positioning placement. A root
            // post-pass — every anchor now has final geometry — gated off by default.
            // Runs before the fragment tree is built (that happens after PerformLayout).
            if (ParentBox == null && NativeAnchorPlacement.Enabled)
            {
                // Native scroll offsets first (P5.8d.2b scroll expansion), so anchor geometry
                // (and everything downstream) sees the scrolled content.
                RunScrollSimulation(this);
                // position:sticky pinning (P5.8d.2b sticky expansion): after scroll so it reads
                // the scrolled geometry; before the anchors, one of which may stick.
                RunStickyPositioning(this);
                RunNativeAnchorPlacement(this);
            }

            // CSS2.1 §10.6.4 block-axis auto-margin centring for out-of-flow boxes whose used
            // height is only final now (content / intrinsic-keyword heights) — the inline axis and
            // definite heights are centred in-line during layout. Runs last so it sees the final
            // (scrolled / anchor-placed) geometry. Powers content-height modal <dialog> and popover
            // vertical centring; inert unless such a box exists. With native placement or without:
            // gated on it, a renderer that bakes anchor positions itself never centred them, and a
            // modal dialog or a popover stood at the top of the viewport.
            if (ParentBox == null)
            {
                CenterOutOfFlowBlockAxis(this);
                RecordScrolledPositions(this, placed: NativeAnchorPlacement.Enabled);
            }

            // Multithreading item #13: count how much of the finished tree sits under a subtree
            // the item proposes to claim. One walk at the root, only while the layout-composition
            // profiler is running; LayoutWorkTrace.Enabled is false everywhere else.
            if (ParentBox == null && LayoutWorkTrace.Enabled)
                LayoutTreeCensus.Record(this);
        }
        catch (Exception ex)
        {
            LayoutEnvironment.ReportLayoutError("Exception in box layout", ex);
        }
        finally
        {
            _pageLayout = null;

            if (--_layoutDepth == 0)
                _layoutRoot = null;
        }
    }

    private static void LayoutNestedBrowsingContexts(CssBox box, ILayoutEnvironment g)
    {
        foreach (var child in box.Boxes)
        {
            if (child.IsNestedBrowsingContextRoot)
            {
                LayoutSubdocument(box, child, g);
            }

            // Descend either way so nested frames (a subframe that itself embeds a frame)
            // are laid out relative to their now-positioned parent subdocument.
            LayoutNestedBrowsingContexts(child, g);
        }
    }

    /// <summary>
    /// Lays out a materialised sub-document subtree (<paramref name="subdocRoot"/>, a
    /// <c>#subdoc-root</c> box) inside its containing frame (<paramref name="frame"/>):
    /// positions it at the frame's content-box origin, sizes it to the content box (the
    /// sub-viewport), and runs the normal block layout so its descendants report geometry
    /// in the main coordinate frame. The static (unscrolled) sub-document position is
    /// used — the bridge applies each frame's own scroll offset separately, exactly as it
    /// does for the main document.
    /// </summary>
    private static void LayoutSubdocument(CssBox frame, CssBox subdocRoot, ILayoutEnvironment g)
    {
        double contentWidth = frame.Size.Width
            - frame.ActualBorderLeftWidth - frame.ActualBorderRightWidth
            - frame.ActualPaddingLeft - frame.ActualPaddingRight;
        double contentHeight = frame.Size.Height
            - frame.ActualBorderTopWidth - frame.ActualBorderBottomWidth
            - frame.ActualPaddingTop - frame.ActualPaddingBottom;

        if (contentWidth <= 0 || contentHeight <= 0)
            return;

        // The #subdoc-root box acts as the sub-viewport: a block filling the frame's
        // content box, against which the sub-document's root element resolves. Marking
        // it a nested viewport root makes a position:fixed descendant anchor to this
        // frame content box (and an abspos descendant with no positioned ancestor
        // resolve against it) rather than the top-level viewport — RF-BRIDGE-1b Track 3.2.
        subdocRoot.Display = CssConstants.Block;
        subdocRoot.IsNestedViewportRoot = true;
        subdocRoot.NestedViewportSize = new SizeF((float)contentWidth, (float)contentHeight);
        // Pin the sub-viewport to the frame content box with explicit used sizes, so the
        // block-layout pass below does not shrink-wrap the height (which a fixed/abspos
        // descendant reads back as the sub-viewport for bottom/right/percentage
        // resolution).
        subdocRoot.Width = subdocRoot.StatedWidth(contentWidth).ToString(System.Globalization.CultureInfo.InvariantCulture) + "px";
        subdocRoot.Height = subdocRoot.StatedHeight(contentHeight).ToString(System.Globalization.CultureInfo.InvariantCulture) + "px";

        var pageRoot = _layoutRoot;
        _layoutRoot = subdocRoot;
        try
        {
            subdocRoot.PerformLayoutImp(g);
        }
        finally
        {
            _layoutRoot = pageRoot;
        }
    }

    public void SetBeforeBox(CssBox before)
    {
        var parent = _parentBox ?? throw new InvalidOperationException("Box has no parent box.");
        int index = parent.Boxes.IndexOf(before);

        if (index < 0)
            throw new Exception("before box doesn't exist on parent");

        parent.Boxes.Remove(this);
        parent.Boxes.Insert(index, this);
    }

    public void SetAllBoxes(CssBox fromBox)
    {
        foreach (var childBox in fromBox.Boxes)
            childBox._parentBox = this;

        Boxes.AddRange(fromBox.Boxes);
        fromBox.Boxes.Clear();
    }

    public virtual void Dispose()
    {
        if (_backgroundImageLoadHandlers != null)
        {
            foreach (var imageLoadHandler in _backgroundImageLoadHandlers)
                imageLoadHandler?.Dispose();
        }

        foreach (var childBox in Boxes)
            childBox.Dispose();
    }

    protected override sealed CssBoxProperties? GetParent() => _parentBox;

    private int GetIndexForList()
    {
        // Phase 2: Read list attributes from CssBoxProperties instead of GetAttribute().
        var parent = ParentBox ?? throw new InvalidOperationException("List item box has no parent box.");
        bool reversed = parent.ListReversed;

        int index;
        if (parent.ListStart.HasValue)
        {
            index = parent.ListStart.Value;
        }
        else if (reversed)
        {
            index = 0;
            foreach (CssBox b in parent.Boxes)
            {
                if (b.Display == CssConstants.ListItem)
                    index++;
            }
        }
        else
        {
            index = 1;
        }

        foreach (CssBox b in parent.Boxes)
        {
            if (b.Equals(this))
                return index;

            if (b.Display == CssConstants.ListItem)
                index += reversed ? -1 : 1;
        }

        return index;
    }

    private void CreateListItemBox(ILayoutEnvironment g)
    {
        if (Display != CssConstants.ListItem || ListStyleType == CssConstants.None)
            return;

        if (_listItemBox == null)
        {
            _listItemBox = new CssBox(null, null, BaseUrl);
            _listItemBox.InheritStyle(this);
            _listItemBox.Display = CssConstants.Inline;
            _listItemBox._htmlContainer = ContainerInt;
            _listItemBox._layoutEnvironment = LayoutEnvironment;

            // CSS Counter Styles 3 §6.1: disc, circle and square are the bullet, the white bullet
            // and the black small square. Circle was a letter "o" and square a spade.
            if (ListStyleType.Equals(CssConstants.Disc, StringComparison.InvariantCultureIgnoreCase))
            {
                _listItemBox.Text = "•".AsMemory();
            }
            else if (ListStyleType.Equals(CssConstants.Circle, StringComparison.InvariantCultureIgnoreCase))
            {
                _listItemBox.Text = "◦".AsMemory();
            }
            else if (ListStyleType.Equals(CssConstants.Square, StringComparison.InvariantCultureIgnoreCase))
            {
                _listItemBox.Text = "▪".AsMemory();
            }
            else if (ListStyleType.Equals(CssConstants.Decimal, StringComparison.InvariantCultureIgnoreCase))
            {
                _listItemBox.Text = (GetIndexForList().ToString(CultureInfo.InvariantCulture) + ".").AsMemory();
            }
            else if (ListStyleType.Equals(CssConstants.DecimalLeadingZero, StringComparison.InvariantCultureIgnoreCase))
            {
                _listItemBox.Text = (GetIndexForList().ToString("00", CultureInfo.InvariantCulture) + ".").AsMemory();
            }
            else
            {
                _listItemBox.Text = (LayoutEnvironment.FormatListMarker(GetIndexForList(), ListStyleType) + ".").AsMemory();
            }

            _listItemBox.ParseToWords();

            _listItemBox.PerformLayoutImp(g);
            _listItemBox.Size = new SizeF((float)_listItemBox.Words[0].Width, (float)_listItemBox.Words[0].Height);
        }

        _listItemBox.RestoreUnturnedWords();
        _listItemBox.Words[0].Left = Location.X - _listItemBox.Size.Width - 5;

        // On the item's first line box, its baseline on that line's, wherever the line is: in a
        // heading the item starts with, too, as browsers draw it. It stood at the top of the item,
        // so beside a heading's larger text the bullet sat by the heading's cap height. With no
        // line, half the item's leading down, where a first line's text would stand (CSS 2.1 §10.8.1).
        _listItemBox.Words[0].Top = CssLayoutEngine.FirstLineBaseline(this) is { } baseline
            ? baseline - (_listItemBox.ActualFont.Height * CssLayoutEngine.TypicalAscentRatio)
            : Location.Y + ActualPaddingTop + CssLayoutEngine.HalfLeading(this);
    }

    internal string GetAttribute(string attribute) => GetAttribute(attribute, string.Empty);
    [return: System.Diagnostics.CodeAnalysis.NotNullIfNotNull(nameof(defaultValue))]
    internal string? GetAttribute(string attribute, string? defaultValue) => HtmlTag != null ? HtmlTag.TryGetAttribute(attribute, defaultValue) : defaultValue;

    internal new void InheritStyle(CssBox? box = null, bool everything = false) => base.InheritStyle(box ?? ParentBox, everything);

    protected override ILayoutFont GetCachedFont(string fontFamily, double fsize, LayoutFontStyle st, string? fontFeatures) => LayoutEnvironment.GetFont(fontFamily, fsize, st, fontFeatures);

    /// <summary>
    /// Resolves the CSS <c>ch</c> unit by measuring the advance of the "0" glyph
    /// in this box's font (CSS Values 3 §5.1.1). Returns <see cref="double.NaN"/>
    /// when no layout environment is wired up yet so the caller can fall back to
    /// the generic approximation.
    /// </summary>
    protected override double GetChWidth()
    {
        var env = LayoutEnvironment;
        if (env is null)
            return double.NaN;

        double width = env.MeasureText(ActualFont, "0").Width;
        return width > 0 ? width : double.NaN;
    }

    /// <summary>
    /// Resolves a colour declaration to pixels, rewriting the CSS Color 4 functions the canonical
    /// parser does not read (<c>oklch()</c>, <c>lab()</c>, <c>color()</c>, <c>color-mix()</c>, …)
    /// into the <c>rgba()</c> form it does — see <see cref="CssColor4"/> for why the conversion
    /// is a normaliser in front of the parser rather than part of it.
    /// </summary>
    /// <remarks>
    /// The rewrite has to happen before <c>ParseColor</c> rather than after it, because the
    /// unresolved path does not fail visibly: an unrecognised value folds to <i>opaque black</i>,
    /// so a colour merely unknown to the parser paints a solid black box rather than nothing.
    /// </remarks>
    protected override BColor GetActualColor(string colorStr) =>
        LayoutEnvironment.ParseColor(
            CssColor4.NormalizeColorFunctions(colorStr, ResolveCurrentColorFor(colorStr)));

    /// <summary>
    /// This element's <c>color</c> in a spelling <see cref="CssColor4"/> can read, but only when
    /// the value being resolved actually names <c>currentcolor</c> inside a colour function — the
    /// bare keyword is substituted by each property's own accessor, and computing
    /// <see cref="CssBoxProperties.ActualColor"/> speculatively would cost a cascade read on every
    /// colour in the document.
    /// </summary>
    /// <remarks>
    /// Re-entrancy is real rather than theoretical: <c>ActualColor</c> resolves the <c>color</c>
    /// property through this same method, so <c>color: color-mix(in srgb, currentcolor, red)</c>
    /// would ask itself for its own answer. The guard returns null on the inner call, which leaves
    /// that mix unconverted — the honest outcome, since the value is self-referential.
    /// </remarks>
    /// <inheritdoc/>
    protected override string? ResolveCurrentColorFor(string? value)
    {
        if (!MayNeedCurrentColor(value) || _resolvingCurrentColor || LayoutEnvironment is null)
            return null;

        _resolvingCurrentColor = true;
        try
        {
            var current = ActualColor;
            return string.Create(
                CultureInfo.InvariantCulture,
                $"rgba({current.R}, {current.G}, {current.B}, {(current.A / 255.0).ToString("0.###", CultureInfo.InvariantCulture)})");
        }
        finally
        {
            _resolvingCurrentColor = false;
        }
    }

    private bool _resolvingCurrentColor;

    protected override PointF GetActualLocation(string X, string Y)
    {
        var vpSize = LayoutEnvironment.ViewportSize;
        var left = CssLengthParser.ParseLength(X, vpSize.Width, GetEmHeight(), null);
        var top = CssLengthParser.ParseLength(Y, vpSize.Height, GetEmHeight(), null);

        return new PointF((float)left, (float)top);
    }

    public override string ToString()
    {
        var tag = HtmlTag != null ? $"<{HtmlTag.Name}>" : "anon";

        if (IsBlock)
        {
            return $"{(ParentBox == null ? "Root: " : string.Empty)}{tag} Block {FontSize}, Children:{Boxes.Count}";
        }
        else if (Display == CssConstants.None)
        {
            return $"{(ParentBox == null ? "Root: " : string.Empty)}{tag} None";
        }
        else
        {
            return $"{(ParentBox == null ? "Root: " : string.Empty)}{tag} {Display}: {Text}";
        }
    }
}
