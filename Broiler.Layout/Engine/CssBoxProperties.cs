using System.Diagnostics.CodeAnalysis;
using Broiler.CSS;
using Broiler.Graphics;
using Broiler.Graphics.Color;
using Broiler.Graphics.Text;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Text.RegularExpressions;


namespace Broiler.Layout.Engine;

internal abstract partial class CssBoxProperties
{
    internal const string InvalidCustomPropertySentinel = "\u0000";

    #region CSS Fields

    private string _borderTopWidth = "medium";
    private string _borderRightWidth = "medium";
    private string _borderBottomWidth = "medium";
    private string _borderLeftWidth = "medium";
    private string _borderTopColor = "black";
    private string _borderRightColor = "black";
    private string _borderBottomColor = "black";
    private string _borderLeftColor = "black";
    private string _outlineColor = string.Empty;
    private string _outlineWidth = "medium";
    private string _outlineStyle = "none";
    private string _outlineOffset = "0";
    private string _overflowX = "visible";
    private string _overflowY = "visible";
    private string _overflowClipMargin = "0px";
    private string _bottom = "auto";
    private string _color = "black";
    private string _cornerRadius = "0";
    private string _fontSize = "medium";
    private string _left = "auto";
    private string _lineHeight = "normal";
    private string _paddingLeft = "0";
    private string _paddingBottom = "0";
    private string _paddingRight = "0";
    private string _paddingTop = "0";
    private string _right = "auto";
    private string _width = "auto";
    private string _height = "auto";
    private string _maxWidth = "none";
    private string _minWidth = "0";
    private string _inlineSize = "auto";
    private string _blockSize = "auto";
    private string _writingMode = "horizontal-tb";
    private string _backgroundColor = "transparent";
    private string _backgroundImage = "none";
    private string _backgroundClip = "border-box";
    private string _clipPath = "none";
    private string _clip = "auto";
    private const string InitialTextIndent = "0";
    private string _textIndent = InitialTextIndent;
    private string _textDecorationColor = "currentcolor";
    private string _top = "auto";
    private string _wordSpacing = "normal";
    private string _letterSpacing = "normal";

    #endregion


    #region Fields

    private PointF _location;
    private SizeF _size;

    private double _actualCornerNw = double.NaN;
    private double _actualCornerNe = double.NaN;
    private double _actualCornerSw = double.NaN;
    private double _actualCornerSe = double.NaN;
    private BColor _actualColor = BColor.Empty;
    private double _actualBackgroundGradientAngle = double.NaN;
    private double _actualHeight = double.NaN;
    private double _actualWidth = double.NaN;
    private double _actualPaddingTop = double.NaN;
    private double _actualPaddingBottom = double.NaN;
    private double _actualPaddingRight = double.NaN;
    private double _actualPaddingLeft = double.NaN;
    private double _actualMarginTop = double.NaN;
    private double _collapsedMarginTop = double.NaN;
    private double _actualMarginBottom = double.NaN;
    private double _actualMarginRight = double.NaN;
    private double _actualMarginLeft = double.NaN;

    // CSS2.1 §8.3: a used margin of `auto` resolves to 0, and the ActualMargin* getters below
    // rewrite the specified string `auto → "0"` (a caching side-effect). That loses the fact that
    // the margin was *specified* auto — which a block's §10.3.3 auto margins and the §10.3.7/§10.6.4
    // abspos/fixed auto-margin centring need. Latch it here (set when a getter first sees `auto`,
    // before the rewrite) so they can ask <see cref="IsSpecifiedMarginLeftAuto"/> after the string has
    // been zeroed, as measuring a box for its content does to the blocks in it.
    private bool _marginLeftWasAuto;
    private bool _marginRightWasAuto;
    private bool _marginTopWasAuto;
    private bool _marginBottomWasAuto;

    /// <summary>Whether <c>margin-left</c> was specified <c>auto</c> (survives the getter's used-value rewrite).</summary>
    internal bool IsSpecifiedMarginLeftAuto => _marginLeftWasAuto || MarginLeft == CssConstants.Auto;
    internal bool IsSpecifiedMarginRightAuto => _marginRightWasAuto || MarginRight == CssConstants.Auto;
    internal bool IsSpecifiedMarginTopAuto => _marginTopWasAuto || MarginTop == CssConstants.Auto;
    internal bool IsSpecifiedMarginBottomAuto => _marginBottomWasAuto || MarginBottom == CssConstants.Auto;

    /// <summary>
    /// Gives the top and bottom margins, both specified <c>auto</c>, the length they came to. They stay
    /// specified <c>auto</c>, whether or not a getter has seen them yet, for the next layout to work them
    /// out again.
    /// </summary>
    private protected void SetUsedAutoBlockMargins(string margin)
    {
        _marginTopWasAuto = _marginBottomWasAuto = true;
        MarginTop = MarginBottom = margin;
        InvalidateActualMargins();
    }

    /// <summary>Drops the cached used margins so a subsequent <c>ActualMargin*</c> read reflects a
    /// margin string just rewritten (e.g. auto-margin centring resolving an <c>auto</c> to a px value).</summary>
    internal void InvalidateActualMargins()
    {
        _actualMarginLeft = double.NaN;
        _actualMarginRight = double.NaN;
        _actualMarginTop = double.NaN;
        _actualMarginBottom = double.NaN;
    }

    // The side margins block layout solved for (see SetSolvedSideMargins), or null where the used
    // margin is the specified one.
    private double? _solvedMarginLeft;
    private double? _solvedMarginRight;

    /// <summary>
    /// Gives this box the side margins its layout solved for (CSS2.1 §10.3.3): what an <c>auto</c>
    /// margin came to, or the margin an over-constrained box gives up. <c>null</c> leaves a margin
    /// as it is specified.
    /// </summary>
    /// <remarks>
    /// They are held apart from the specified margins, which are what the next layout, perhaps at
    /// another width, solves them from again, and what the content of a box around this one is
    /// measured with: CSS Sizing 3 §5.2.1 counts an <c>auto</c> margin as zero there. Written over
    /// the specified ones, they stayed as the first layout had them: a 200px block with
    /// <c>margin: 0 auto</c>, centred 400px in on a 1000px page, stood 400px in when the same boxes
    /// were laid out again at 600px, where browsers put it 200px in.
    /// </remarks>
    private protected void SetSolvedSideMargins(double? left, double? right)
    {
        _solvedMarginLeft = left;
        _solvedMarginRight = right;
    }

    /// <summary>
    /// Whether the content of a box around this one is being measured for its intrinsic width.
    /// Overridden in <see cref="CssBox"/>, which has the box tree.
    /// </summary>
    protected virtual bool IsInsideContentMeasurement() => false;

    private double _actualBorderTopWidth = double.NaN;
    private double _actualBorderLeftWidth = double.NaN;
    private double _actualBorderBottomWidth = double.NaN;
    private double _actualBorderRightWidth = double.NaN;
    private double _actualOutlineWidth = double.NaN;
    private double _actualOutlineOffset = double.NaN;
    private double _actualOverflowClipMargin = double.NaN;
    private BColor _actualOutlineColor = BColor.Empty;
    private double _actualMaxWidth = double.NaN;
    private double _actualMinWidth = double.NaN;

    /// <summary>
    /// the width of whitespace between words
    /// </summary>
    private double _actualLineHeight = double.NaN;
    private double _actualTextIndent = double.NaN;
    private double _actualBorderSpacingHorizontal = double.NaN;
    private double _actualBorderSpacingVertical = double.NaN;
    private BColor _actualBackgroundGradient = BColor.Empty;
    private BColor _actualBorderTopColor = BColor.Empty;
    private BColor _actualBorderLeftColor = BColor.Empty;
    private BColor _actualBorderBottomColor = BColor.Empty;
    private BColor _actualBorderRightColor = BColor.Empty;
    private BColor _actualTextDecorationColor = BColor.Empty;
    private BColor _actualBackgroundColor = BColor.Empty;
    private ILayoutFont? _actualFont;

    /// <summary>
    /// How many times the size of the keyword in <see cref="_fontSize"/> this one is. It is 1, but for what is
    /// <c>smaller</c> or <c>larger</c> than a keyword: that is a multiple of <c>medium</c>, 1/1.2 of it for the former in
    /// <c>medium</c> text (<see cref="SetFontSize"/>).
    /// </summary>
    private double _fontSizeScale = 1;

    /// <summary>
    /// The box whose font size the one in <see cref="_fontSize"/> is relative to, as long as it waits for the viewport
    /// (<see cref="FontSize"/>): the parent of the box that declares it, for the boxes that inherit it as well.
    /// </summary>
    private CssBoxProperties? _fontSizeBasis;

    /// <summary>
    /// The root element that a <c>rem</c> in <see cref="_fontSize"/> goes by, for as long. The box that declares the size
    /// may be out of the tree by then, as an inline box with a block in it is.
    /// </summary>
    private CssBoxProperties? _fontSizeRoot;

    /// <summary>
    /// The box that declares the <see cref="WordSpacing"/> which this one inherited, or null where it is its own.
    /// </summary>
    private CssBoxProperties? _wordSpacingDeclarer;

    /// <summary>The same for <see cref="LetterSpacing"/>.</summary>
    private CssBoxProperties? _letterSpacingDeclarer;

    /// <summary>The same for <see cref="TextUnderlineOffset"/>.</summary>
    private CssBoxProperties? _underlineOffsetDeclarer;
    private string _textUnderlineOffset = CssConstants.Auto;

    #endregion


    #region CSS Properties

    public string BorderBottomWidth
    {
        get { return _borderBottomWidth; }
        set
        {
            _borderBottomWidth = value;
            _actualBorderBottomWidth = float.NaN;
        }
    }

    public string BorderLeftWidth
    {
        get { return _borderLeftWidth; }
        set
        {
            _borderLeftWidth = value;
            _actualBorderLeftWidth = float.NaN;
        }
    }

    public string BorderRightWidth
    {
        get { return _borderRightWidth; }
        set
        {
            _borderRightWidth = value;
            _actualBorderRightWidth = float.NaN;
        }
    }

    public string BorderTopWidth
    {
        get { return _borderTopWidth; }
        set
        {
            _borderTopWidth = value;
            _actualBorderTopWidth = float.NaN;
        }
    }

    private string _borderBottomStyle = "none";
    private string _borderLeftStyle = "none";
    private string _borderRightStyle = "none";
    private string _borderTopStyle = "none";

    /// <summary>CSS2.1 §8.5.3: Changing border-style affects the used border-width
    /// (style "none"/"hidden" forces width to zero), so invalidate the cached
    /// actual width whenever the style changes.</summary>
    public string BorderBottomStyle
    {
        get => _collapsedBorders?.Bottom.Style ?? _borderBottomStyle;
        set { _borderBottomStyle = value; _actualBorderBottomWidth = double.NaN; }
    }

    public string BorderLeftStyle
    {
        get => _collapsedBorders?.Left.Style ?? _borderLeftStyle;
        set { _borderLeftStyle = value; _actualBorderLeftWidth = double.NaN; }
    }

    public string BorderRightStyle
    {
        get => _collapsedBorders?.Right.Style ?? _borderRightStyle;
        set { _borderRightStyle = value; _actualBorderRightWidth = double.NaN; }
    }

    public string BorderTopStyle
    {
        get => _collapsedBorders?.Top.Style ?? _borderTopStyle;
        set { _borderTopStyle = value; _actualBorderTopWidth = double.NaN; }
    }

    public string BorderBottomColor
    {
        get { return ResolveCssVariables(_borderBottomColor); }
        set
        {
            _borderBottomColor = value;
            _actualBorderBottomColor = BColor.Empty;
        }
    }

    public string BorderLeftColor
    {
        get { return ResolveCssVariables(_borderLeftColor); }
        set
        {
            _borderLeftColor = value;
            _actualBorderLeftColor = BColor.Empty;
        }
    }

    public string BorderRightColor
    {
        get { return ResolveCssVariables(_borderRightColor); }
        set
        {
            _borderRightColor = value;
            _actualBorderRightColor = BColor.Empty;
        }
    }

    public string BorderTopColor
    {
        get { return ResolveCssVariables(_borderTopColor); }
        set
        {
            _borderTopColor = value;
            _actualBorderTopColor = BColor.Empty;
        }
    }

    public string BorderSpacing { get; set; } = "0";
    public string BorderCollapse { get; set; } = "separate";

    private CollapsedBorderSides? _collapsedBorders;

    /// <summary>
    /// The borders the collapsing border model gives this table or table cell in place of its own
    /// (CSS 2.1 §17.6.2): half of each collapsed border on its edges, in the style and colour that
    /// won there. The used border widths, styles and colours are these while it is set. Null
    /// outside that model; the table's layout sets it.
    /// </summary>
    internal CollapsedBorderSides? CollapsedBorders
    {
        get => _collapsedBorders;
        set => _collapsedBorders = value;
    }

    /// <summary>The style of this box's own top border, whatever a collapsing table makes of it.</summary>
    internal string AuthoredBorderTopStyle => _borderTopStyle;

    /// <summary>The style of this box's own right border, whatever a collapsing table makes of it.</summary>
    internal string AuthoredBorderRightStyle => _borderRightStyle;

    /// <summary>The style of this box's own bottom border, whatever a collapsing table makes of it.</summary>
    internal string AuthoredBorderBottomStyle => _borderBottomStyle;

    /// <summary>The style of this box's own left border, whatever a collapsing table makes of it.</summary>
    internal string AuthoredBorderLeftStyle => _borderLeftStyle;

    /// <summary>
    /// CSS 2.1 §17.5.2: <c>fixed</c> lays a table with a width of its own out by the fixed table
    /// layout algorithm, which sizes its columns from their own widths and its first row's, and
    /// not from their content; <c>auto</c>, the initial value, by the automatic one. Not inherited.
    /// </summary>
    public string TableLayout { get; set; } = CssConstants.Auto;

    // CSS UI §2: outline is painted just outside the border edge and does not
    // affect layout. Stored uniformly (outline cannot be set per-side).
    // Backing fields invalidate the lazily-resolved used values on set, matching
    // the border-width/-colour caching pattern so repeated paint-time reads of
    // ActualOutline* don't re-parse the length/colour strings.
    public string OutlineWidth
    {
        get => _outlineWidth;
        set { _outlineWidth = value; _actualOutlineWidth = double.NaN; }
    }
    public string OutlineStyle
    {
        // CSS UI §2: outline-style none/hidden forces the used width to zero, so
        // invalidate the cached used width when the style changes.
        get => _outlineStyle;
        set { _outlineStyle = value; _actualOutlineWidth = double.NaN; }
    }
    public string OutlineColor
    {
        get => ResolveCssVariables(_outlineColor);
        set { _outlineColor = value ?? string.Empty; _actualOutlineColor = BColor.Empty; }
    }
    public string OutlineOffset
    {
        get => _outlineOffset;
        set { _outlineOffset = value; _actualOutlineOffset = double.NaN; }
    }

    /// <summary>Used outline width in px; 0 when the outline style is none/hidden.</summary>
    public double ActualOutlineWidth
    {
        get
        {
            if (double.IsNaN(_actualOutlineWidth))
            {
                if (string.IsNullOrEmpty(OutlineStyle) || OutlineStyle == CssConstants.None
                    || OutlineStyle.Equals("hidden", StringComparison.OrdinalIgnoreCase))
                    _actualOutlineWidth = 0;
                else
                    // Paint-only used length: scale by zoom exactly like the border widths (absolute /
                    // thin·medium·thick keyword × EffectiveZoom, em rides the already-zoomed font).
                    _actualOutlineWidth = ParseBorderWidth(OutlineWidth);
            }

            return _actualOutlineWidth;
        }
    }

    /// <summary>Used outline-offset in px (the gap between border edge and outline).</summary>
    public double ActualOutlineOffset
    {
        get
        {
            if (double.IsNaN(_actualOutlineOffset))
                // Paint-only used length (may be negative); absolute × EffectiveZoom, em rides the font.
                _actualOutlineOffset = ParseUsedLength(OutlineOffset, 0);

            return _actualOutlineOffset;
        }
    }

    /// <summary>
    /// CSS Overflow §4: the <c>overflow-clip-margin</c> property. Expands the
    /// overflow clip edge outward by a <c>&lt;length [0,∞]&gt;</c> for boxes that
    /// clip without scrolling (<c>overflow: clip</c> or paint containment). A
    /// leading <c>&lt;visual-box&gt;</c> keyword (content-/padding-/border-box) is
    /// accepted and ignored here — the clip base stays the padding box.
    /// </summary>
    public string OverflowClipMargin
    {
        get => _overflowClipMargin;
        set { _overflowClipMargin = value; _actualOverflowClipMargin = double.NaN; }
    }

    /// <summary>Used overflow-clip-margin in px (outward clip-edge expansion; never negative).</summary>
    public double ActualOverflowClipMargin
    {
        get
        {
            if (double.IsNaN(_actualOverflowClipMargin))
            {
                // Drop an optional leading <visual-box> keyword and keep the length token.
                var token = _overflowClipMargin;
                if (!string.IsNullOrEmpty(token))
                {
                    foreach (var part in CssUtils.SplitOutsideFunctions(token))
                        if (char.IsDigit(part[0]) || part[0] is '.' or '+' or '-' || part.Contains('('))
                        {
                            token = part;
                            break;
                        }
                }

                var px = string.IsNullOrEmpty(token)
                    ? 0
                    // Paint-only used length; absolute × EffectiveZoom, em rides the font. Clamp to ≥0 per grammar.
                    : ApplyZoomToLength(token, ParseLength(token, 0));
                _actualOverflowClipMargin = Math.Max(0, px);
            }

            return _actualOverflowClipMargin;
        }
    }

    /// <summary>
    /// Used outline colour. The initial value (<c>auto</c>/<c>invert</c>) and an
    /// unset colour resolve to <c>currentColor</c> (the element's text colour),
    /// matching modern browsers.
    /// </summary>
    public BColor ActualOutlineColor
    {
        get
        {
            string c = OutlineColor;
            if (string.IsNullOrEmpty(c)
                || c.Equals("auto", StringComparison.OrdinalIgnoreCase)
                || c.Equals("invert", StringComparison.OrdinalIgnoreCase)
                || c.Equals("currentcolor", StringComparison.OrdinalIgnoreCase))
                return ActualColor; // cached element colour

            if (_actualOutlineColor.IsEmpty)
                _actualOutlineColor = GetActualColor(c);

            return _actualOutlineColor;
        }
    }

    public string CornerRadius
    {
        get { return _cornerRadius; }
        set
        {
            string raw = value ?? string.Empty;

            // `border-radius: <horizontal> / <vertical>` gives elliptical corners. The vertical half
            // used to be cut off here and thrown away, so `75px / 50px` rounded as if it were
            // `75px` — circular corners on a shape the author asked to be an ellipse. Each corner
            // now carries "<h> <v>", the same two-value form the per-corner longhands accept.
            int slashIndex = CssUtils.TopLevelSlashIndex(raw);
            List<string> vertical = slashIndex >= 0 ? CssUtils.SplitOutsideFunctions(raw[(slashIndex + 1)..]) : [];
            if (slashIndex >= 0)
                raw = raw[..slashIndex];

            List<string> r = CssUtils.SplitOutsideFunctions(raw);

            // border-radius lists its corners clockwise from the top-left, and fills a short list
            // by mirroring: 2 values are the two diagonals, 3 leave the bottom-left to match the
            // top-right. This used to read the list as if the first value were the top-RIGHT corner,
            // so `border-radius: 5px 60px 5px 5px` cut the top-left where CSS cuts the top-right,
            // and a 3-value list never assigned the bottom-left at all. Invisible while every corner
            // shares a radius, which is nearly every use of the property.
            static string[] ExpandCorners(List<string> values) => values.Count switch
            {
                // top-left, top-right, bottom-right, bottom-left
                1 => [values[0], values[0], values[0], values[0]],
                2 => [values[0], values[1], values[0], values[1]],
                3 => [values[0], values[1], values[2], values[1]],
                _ => [values[0], values[1], values[2], values[3]],
            };

            if (r.Count is >= 1 and <= 4)
            {
                var horizontal = ExpandCorners(r);
                // The vertical list expands over the corners by the same rule, so each corner keeps
                // its own pair rather than borrowing a neighbour's.
                var verticalByCorner = vertical.Count is >= 1 and <= 4 ? ExpandCorners(vertical) : null;

                string Corner(int corner) => verticalByCorner is null
                    ? horizontal[corner]
                    : horizontal[corner] + " " + verticalByCorner[corner];

                CornerNwRadius = Corner(0);
                CornerNeRadius = Corner(1);
                CornerSeRadius = Corner(2);
                CornerSwRadius = Corner(3);
            }

            _cornerRadius = value ?? "0";
        }
    }

    public string CornerNwRadius { get; set; } = "0";
    public string CornerNeRadius { get; set; } = "0";
    public string CornerSeRadius { get; set; } = "0";
    public string CornerSwRadius { get; set; } = "0";
    public string MarginBottom { get; set; } = "0";
    public string MarginLeft { get; set; } = "0";
    public string MarginRight { get; set; } = "0";
    public string MarginTop { get; set; } = "0";

    /// <summary>
    /// CSS Box Model 4 §6.2 <c>margin-trim</c>: controls trimming of a box's
    /// own margins adjacent to its content edges (e.g. the block-start margin
    /// of the first child and the block-end margin of the last child).
    /// Not inherited.  Default <c>none</c>.
    /// </summary>
    public string MarginTrim { get; set; } = "none";

    public string PaddingBottom
    {
        get { return _paddingBottom; }
        set
        {
            _paddingBottom = value;
            _actualPaddingBottom = double.NaN;
        }
    }

    public string PaddingLeft
    {
        get { return _paddingLeft; }
        set
        {
            _paddingLeft = value;
            _actualPaddingLeft = double.NaN;
        }
    }

    public string PaddingRight
    {
        get { return _paddingRight; }
        set
        {
            _paddingRight = value;
            _actualPaddingRight = double.NaN;
        }
    }

    public string PaddingTop
    {
        get { return _paddingTop; }
        set
        {
            _paddingTop = value;
            _actualPaddingTop = double.NaN;
        }
    }

    public string PageBreakInside { get; set; } = CssConstants.Auto;

    /// <summary>
    /// CSS Fragmentation 3 §3 <c>break-before</c>: whether a fragmentation break is forced
    /// immediately before this box. <c>auto</c> (the initial value) forces nothing; <c>page</c>,
    /// <c>always</c>, <c>left</c>, <c>right</c>, <c>recto</c> and <c>verso</c> force a page break.
    /// The legacy <c>page-break-before</c> is an alias and lands here too.
    /// </summary>
    public string BreakBefore { get; set; } = CssConstants.Auto;

    /// <summary>
    /// CSS Fragmentation 3 §3 <c>break-after</c> — the same, immediately after this box. Aliased by
    /// the legacy <c>page-break-after</c>.
    /// </summary>
    public string BreakAfter { get; set; } = CssConstants.Auto;

    /// <summary>
    /// CSS Paged Media 3 §3.4 <c>page</c>: the name of the page type this box is laid out on.
    /// <c>auto</c> (the initial value) is not inherited but resolves to the nearest ancestor's
    /// non-<c>auto</c> value — see <c>CssBox.UsedPageName</c>, which is what the fragmentation
    /// rule reads.
    /// </summary>
    public string Page { get; set; } = CssConstants.Auto;

    public string Left
    {
        get { return _left; }
        set
        {
            _left = value;

            if (Position == CssConstants.Fixed)
                Location = GetActualLocation(Left, Top);
        }
    }

    public string Top
    {
        get { return _top; }
        set
        {
            _top = value;

            if (Position == CssConstants.Fixed)
                Location = GetActualLocation(Left, Top);
        }
    }

    public string Right
    {
        get { return _right; }
        set { _right = value; }
    }

    public string Bottom
    {
        get { return _bottom; }
        set { _bottom = value; }
    }

    public string Width
    {
        get => ResolveWidth(SpecifiedWidth, CssConstants.Auto);
        set
        {
            // Of vertical text, this is the height that layout reads (ResolvePhysicalSize).
            _width = value;
            _actualWidth = double.NaN;
            _actualHeight = double.NaN;
        }
    }
    public string MaxWidth
    {
        get => ResolveWidth(SpecifiedMaxWidth, "none");
        set { _maxWidth = value; _actualMaxWidth = double.NaN; }
    }
    public string MinWidth
    {
        get => ResolveWidth(SpecifiedMinWidth, "0");
        set { _minWidth = value; _actualMinWidth = double.NaN; }
    }

    /// <summary>
    /// The limits of <see cref="Width"/> and <see cref="Height"/>, whichever sizes of the box on the page those are. A box
    /// with vertical text is laid out on its side and turned afterwards: its height on the page is its width until then
    /// (see <see cref="ResolvePhysicalSize"/>), and these are turned with it (<see cref="HasTurnedLimits"/>).
    /// </summary>
    /// <remarks>
    /// <see cref="MinWidth"/> and the others are always the limits of the width and the height on the page. Layout held the
    /// turned sizes to them: a float with vertical text and <c>min-width: 200px</c> was no wider than its lines, and one with
    /// <c>min-height: 200px</c> was 200px wide as well.
    /// </remarks>
    internal string FrameMinWidth => HasTurnedLimits() ? ResolveWidth(SpecifiedMinHeight, "0") : MinWidth;

    /// <inheritdoc cref="FrameMinWidth"/>
    internal string FrameMaxWidth => HasTurnedLimits() ? ResolveWidth(SpecifiedMaxHeight, "none") : MaxWidth;

    /// <inheritdoc cref="FrameMinWidth"/>
    internal string FrameMinHeight => HasTurnedLimits() ? ResolveStretch(SpecifiedMinWidth, "0", isWidth: false) : MinHeight;

    /// <inheritdoc cref="FrameMinWidth"/>
    internal string FrameMaxHeight => HasTurnedLimits() ? ResolveStretch(SpecifiedMaxWidth, "none", isWidth: false) : MaxHeight;

    /// <summary>
    /// Whether the author gave the box a <c>min-width</c>, or the flow-relative minimum that is one in its
    /// writing mode, as <see cref="IsMinHeightSpecified"/> has it for the height.
    /// </summary>
    internal bool IsMinWidthSpecified
    {
        get => _isMinWidthSpecified
            || !string.IsNullOrEmpty(IsVerticalWritingMode(WritingMode) ? MinBlockSize : MinInlineSize);
        set => _isMinWidthSpecified = value;
    }

    private bool _isMinWidthSpecified;

    /// <summary>
    /// The sizes as the author gave them, <c>stretch</c> among them, which <see cref="Width"/> and the
    /// others give layout worked out for this box: what a child that inherits one takes. While layout has
    /// stated a width or a height of its own for a pass, that is the one (<see cref="StatedSizes"/>). One that
    /// goes by the content has its name of today (<see cref="WithoutPrefix"/>).
    /// </summary>
    internal string SpecifiedWidth => _statedWidth ?? OwnWidth;
    internal string SpecifiedMinWidth => WithoutPrefix(ResolvePhysicalBound(_minWidth, MinInlineSize, MinBlockSize, "0"));
    internal string SpecifiedMaxWidth => WithoutPrefix(ResolvePhysicalBound(_maxWidth, MaxInlineSize, MaxBlockSize, "none"));
    internal string SpecifiedHeight => _statedHeight ?? OwnHeight;
    internal string SpecifiedMinHeight => WithoutPrefix(ResolvePhysicalBound(_minHeight, MinBlockSize, MinInlineSize, "0"));
    internal string SpecifiedMaxHeight => WithoutPrefix(ResolvePhysicalBound(_maxHeight, MaxBlockSize, MaxInlineSize, "none"));

    /// <summary>The width that the author gave the box, also while layout has stated another for a pass.</summary>
    private protected string OwnWidth => WithoutPrefix(ResolvePhysicalSize(_width, isWidth: true));

    /// <summary>The height that the author gave the box, as <see cref="OwnWidth"/>.</summary>
    private protected string OwnHeight => WithoutPrefix(ResolvePhysicalSize(_height, isWidth: false));

    /// <summary>
    /// <paramref name="size"/>, or <c>max-content</c> for <c>-webkit-max-content</c> or <c>-moz-max-content</c>, the older names
    /// that pages still give beside it or alone, and so on for <c>min-content</c> and <c>fit-content</c>.
    /// </summary>
    private static string WithoutPrefix(string size) =>
        size is ['-', 'w' or 'W' or 'm' or 'M', ..] && size.EndsWith("-content", StringComparison.OrdinalIgnoreCase)
            ? size[(size.IndexOf('-', 1) + 1)..]
            : size;

    /// <summary>
    /// The sizes that layout has stated for this box for a pass, which it reads as <see cref="Width"/> and
    /// <see cref="Height"/> in place of the box's own, each null where it has stated none. What they were
    /// before the pass is put back after it.
    /// </summary>
    /// <remarks>
    /// They are not written over the box's own, because those are not always read as they are written
    /// (<see cref="ResolvePhysicalSize"/>). The two sizes of vertical text are swapped where they are read, and
    /// an <c>inline-size</c> or a <c>block-size</c> is read before them, or in horizontal text in place of an
    /// <c>auto</c>.
    /// </remarks>
    internal (string? Width, string? Height) StatedSizes
    {
        get => (_statedWidth, _statedHeight);
        set
        {
            (_statedWidth, _statedHeight) = value;
            _actualWidth = double.NaN;
            _actualHeight = double.NaN;
        }
    }

    private string? _statedWidth;
    private string? _statedHeight;

    /// <summary>
    /// <paramref name="size"/>, one of the box's sizes, as layout reads it: <c>stretch</c> worked out for
    /// this box (see <see cref="StretchSize"/>), and any other as it is.
    /// </summary>
    /// <param name="initial">What the size is where a box can't stretch in it.</param>
    private protected string ResolveStretch(string size, string initial, bool isWidth) =>
        IsStretch(size) ? StretchSize(size, initial, isWidth) : size;

    /// <summary>
    /// The same for <paramref name="size"/>, the width that the box is laid out with, or a minimum or a maximum of that. One that
    /// goes by the content, as <c>max-content</c>, is worked out as well where layout cannot measure that
    /// (<see cref="HasContentWidth"/>).
    /// </summary>
    private string ResolveWidth(string size, string initial)
    {
        size = ResolveStretch(size, initial, isWidth: true);
        return CssBox.IsSizeByContent(size) && !HasContentWidth() ? WidthOfReplacedContent(size, initial) : size;
    }

    /// <summary>
    /// Whether layout can tell how wide the content of this box makes it. Overridden in <see cref="CssBox"/>, which has it.
    /// </summary>
    protected virtual bool HasContentWidth() => true;

    /// <summary>
    /// <paramref name="size"/>, one that goes by the content, as the length that it comes to for this box, a replaced one whose
    /// content layout cannot measure. Where that has no width either, a width stays as it is, and a limit is
    /// <paramref name="initial"/>, none. Overridden in <see cref="CssBox"/>, which has the element.
    /// </summary>
    protected virtual string WidthOfReplacedContent(string size, string initial) => size;

    /// <summary>
    /// Whether a size is <c>stretch</c> (CSS Sizing 3 §3.2), or <c>-webkit-fill-available</c>, its older
    /// name, which pages still give beside it or alone.
    /// </summary>
    internal static bool IsStretch(string? size) => size?.Length switch
    {
        7 => size.Equals("stretch", StringComparison.OrdinalIgnoreCase),
        22 => size.Equals("-webkit-fill-available", StringComparison.OrdinalIgnoreCase),
        _ => false,
    };

    /// <summary>
    /// A <c>stretch</c> size as a length or percentage. Overridden in <see cref="CssBox"/>, which has the
    /// box tree; the property base has no containing block to stretch in.
    /// </summary>
    protected virtual string StretchSize(string size, string initial, bool isWidth) => size;

    /// <summary>
    /// Resolves <see cref="FrameMaxWidth"/> against a percentage basis, caching the
    /// result when it is basis-independent (an absolute length with no
    /// percentage term) so the repeated max-width clamps in width resolution do
    /// not re-tokenize a fixed cap such as <c>"300px"</c>. Percentage caps still
    /// resolve against the supplied basis every call.
    /// </summary>
    protected double ResolveMaxWidthLength(double basis)
        => ResolveCachedConstraintLength(FrameMaxWidth, basis, ref _actualMaxWidth);

    /// <summary>Cached <see cref="FrameMinWidth"/> resolution; see <see cref="ResolveMaxWidthLength"/>.</summary>
    protected double ResolveMinWidthLength(double basis)
        => ResolveCachedConstraintLength(FrameMinWidth, basis, ref _actualMinWidth);

    private double ResolveCachedConstraintLength(string value, double basis, ref double cache)
    {
        if (!double.IsNaN(cache))
            return cache;

        double resolved = ParseLengthWithLineHeight(value, basis);

        // Only an absolute length (no percentage term) is independent of the
        // basis; cache it. Percentage / expression-with-% values differ per
        // basis and are re-resolved on every call.
        if (value != null && value.IndexOf('%') < 0)
            cache = resolved;

        return resolved;
    }
    /// <summary>
    /// True when this absolutely/fixed-positioned box has already had its
    /// <see cref="CssBoxProperties.Location"/> advanced to its final CSS
    /// <c>left</c>/<c>top</c> offset by the positioning pass, so its inline
    /// content flows at that final origin. <c>AdjustAbsolutePosition</c> must then
    /// NOT re-add the offset (it would double it). Boxes whose Location stays at
    /// the static position (e.g. native form controls) keep this false and still
    /// rely on <c>AdjustAbsolutePosition</c>.
    /// </summary>
    internal bool AbsposLocationFinalized { get; set; }

    /// <summary>
    /// The height of its containing block's padding box this absolutely positioned box was last
    /// placed against, or null before it was. A containing block whose height comes from its content
    /// has none yet while the box is laid out, and lays the box out again once it has
    /// (<c>CssBox.LayOutAbsposAgainstResolvedHeight</c>). Of one with vertical text, the width.
    /// </summary>
    internal double? AbsposContainingBlockHeight { get; set; }

    /// <summary>
    /// The static position (CSS2.1 §10.3.7 / §10.6.4) an out-of-flow box would
    /// occupy in its inline formatting context: its place on its line. Recorded by
    /// the inline layout (<see cref="InlineStaticPositions"/>) so that when the box's
    /// block layout resolves its used position, an axis with <c>auto</c> insets falls
    /// back to this inline static position instead of the block-flow static
    /// (top of the containing block), which does not model inline placement.
    /// Null when the box was not flowed through an inline formatting context.
    /// </summary>
    internal InlineStaticPosition? InlineStaticPosition { get; set; }

    /// <summary>
    /// For a float among a block's inline content: where the content before it left it in the
    /// block's last line layout, which decides the line it is placed on (see
    /// <see cref="InlineFloats"/>). Null when the float was not flowed through inline content.
    /// </summary>
    internal InlineFloatPlacement? InlineFloatPlacement { get; set; }

    /// <summary>
    /// For a float placed from <see cref="InlineFloatPlacement"/>: the highest its margin box
    /// could go, from where the content before it was then. The block lays its lines out again
    /// only when that has moved.
    /// </summary>
    internal InlineFloatFloor? InlineFloatFloor { get; set; }

    /// <summary>
    /// The lines this absolutely positioned child of a grid is placed between (CSS Grid §9), where it names
    /// any: the grid's track-sizing pass finds them, and
    /// <see cref="CssBox.GetAbsoluteContainingBlockPaddingBox"/> has the area between them as the containing
    /// block. Null for every other box.
    /// </summary>
    internal GridAreaLines? AbsposGridLines { get; set; }

    /// <summary>
    /// <see cref="AbsposGridLines"/> as they were on the page when this box was last placed.
    /// </summary>
    internal GridAreaLines? PlacedBetweenGridLines { get; set; }

    /// <summary>
    /// When this box is an in-flow grid item, the width of the grid area the grid container's
    /// track-sizing pass gave it, recorded once the grid's columns are sized. CSS Grid §6.2 makes
    /// that area the item's containing block, so the item's percentage margins and padding refer to
    /// it (see <see cref="CssBox.TryGetPercentageBasisWidth"/>). Null before then, and for every
    /// other box.
    /// </summary>
    internal double? GridAreaWidth { get; set; }

    /// <summary>
    /// The height of that area, for a block-level image that is the item: a percentage of its height, or of a limit of
    /// that, refers to it (see <see cref="CssBox.HeightOfAreaAroundThisImage"/>). <see cref="double.NaN"/> while the
    /// pass sizes the grid's rows, when it is not known, and null before that.
    /// </summary>
    /// <remarks>
    /// While the grid, or a box around it, is measured by its content, this is the one that is found for that, and the one of
    /// the last layout stays as it is. In a grid with a ratio of 2, a 30px image with <c>height: 100%</c> made it 30px wide in
    /// the first layout, and 15px in the next.
    /// </remarks>
    internal double? GridAreaHeight
    {
        get => IsInsideContentMeasurement() ? _measuredGridAreaHeight : _gridAreaHeight;
        set
        {
            if (IsInsideContentMeasurement())
                _measuredGridAreaHeight = value;
            else
                _gridAreaHeight = value;
        }
    }

    private double? _gridAreaHeight;
    private double? _measuredGridAreaHeight;

    /// <summary>
    /// CSS Grid Level 2 §7.3 (subgrid): when this box is a grid item whose
    /// <c>grid-template-columns</c> is <c>subgrid</c>, the parent grid's
    /// track-sizing pass records here the sizes (px) of the parent tracks this
    /// item's grid area spans, so the subgrid lays its own items out into the
    /// inherited tracks instead of parsing a template. Null when not a
    /// column-subgrid or not yet resolved by the parent. <see cref="SubgridRowSizes"/>
    /// is the analogous row-axis inheritance; the gaps carry the parent's gutters,
    /// which a subgridded axis adopts (CSS Grid L2 §7.3).
    /// </summary>
    internal double[] SubgridColumnSizes { get; set; } = [];
    internal double[] SubgridRowSizes { get; set; } = [];
    internal double? SubgridColumnGap { get; set; }
    internal double? SubgridRowGap { get; set; }

    public string Height
    {
        get => _heightFromItsRow ?? ResolveStretch(SpecifiedHeight, CssConstants.Auto, isWidth: false);
        set
        {
            _height = value;
            _actualWidth = double.NaN;
            _actualHeight = double.NaN;
        }
    }

    /// <summary>
    /// What <see cref="Height"/> is while a table lays this cell out, whose height is that of its row (see
    /// <c>CssBox.LayOutForItsRow</c>). Null at any other time, when it is the box's own.
    /// </summary>
    /// <remarks>
    /// Not one of the <see cref="StatedSizes"/>, as what other passes state is: this pass asks for the height that the cell
    /// declares, too (<c>CssBox.TryGetOwnHeight</c>).
    /// </remarks>
    private protected string? HeightFromItsRow
    {
        get => _heightFromItsRow;
        set
        {
            _heightFromItsRow = value;
            _actualHeight = double.NaN;
        }
    }

    private string? _heightFromItsRow;

    public string MaxHeight
    {
        get => ResolveStretch(SpecifiedMaxHeight, "none", isWidth: false);
        set { _maxHeight = value; _actualMaxWidth = double.NaN; }
    }

    public string MinHeight
    {
        get => ResolveStretch(SpecifiedMinHeight, "0", isWidth: false);
        set { _minHeight = value; _actualMinWidth = double.NaN; }
    }

    private string _maxHeight = "none";
    private string _minHeight = "0";

    /// <summary>
    /// Whether the author declared <c>min-height</c> (or a logical <c>min-block-size</c>/
    /// <c>min-inline-size</c> that resolves to it) at all. The block-axis twin of
    /// <see cref="IsMinWidthSpecified"/>, and needed for the same reason: <see cref="MinHeight"/>
    /// defaults to <c>"0"</c>, so its value alone cannot tell an undeclared minimum from an
    /// explicit <c>min-height: 0</c>. CSS Flexbox §4.5 turns on exactly that distinction — an
    /// undeclared minimum on a flex item is <c>auto</c> and floors the item at its content, while
    /// <c>min-height: 0</c> is the idiom that deliberately lets a column flex item shrink past it.
    /// </summary>
    /// <remarks>
    /// The logical halves need no flag of their own: <see cref="MinBlockSize"/> and
    /// <see cref="MinInlineSize"/> default to the empty string rather than to <c>"0"</c>, so a
    /// value there already <em>is</em> the declaration. Which of the two lands on the physical
    /// block axis follows the writing mode, exactly as <see cref="MinHeight"/> resolves it.
    /// </remarks>
    internal bool IsMinHeightSpecified
    {
        get => _isMinHeightSpecified
            || !string.IsNullOrEmpty(IsVerticalWritingMode(WritingMode) ? MinInlineSize : MinBlockSize);
        set => _isMinHeightSpecified = value;
    }

    private bool _isMinHeightSpecified;

    /// <summary>
    /// CSS Logical 1 §4: the flow-relative minimum and maximum sizes. Stored on their own rather
    /// than folded into the physical longhands, for the same reason
    /// <see cref="BlockSize"/> is: which physical axis each names depends on the box's writing
    /// mode, and the mode is not settled while the cascade is applying declarations.
    /// </summary>
    public string MinBlockSize
    {
        get => _minBlockSize;
        set { _minBlockSize = value; _actualMinWidth = double.NaN; }
    }

    /// <inheritdoc cref="MinBlockSize"/>
    public string MaxBlockSize
    {
        get => _maxBlockSize;
        set { _maxBlockSize = value; _actualMaxWidth = double.NaN; }
    }

    /// <inheritdoc cref="MinBlockSize"/>
    public string MinInlineSize
    {
        get => _minInlineSize;
        set { _minInlineSize = value; _actualMinWidth = double.NaN; }
    }

    /// <inheritdoc cref="MinBlockSize"/>
    public string MaxInlineSize
    {
        get => _maxInlineSize;
        set { _maxInlineSize = value; _actualMaxWidth = double.NaN; }
    }

    private string _minBlockSize = string.Empty;
    private string _maxBlockSize = string.Empty;
    private string _minInlineSize = string.Empty;
    private string _maxInlineSize = string.Empty;

    /// <summary>CSS Sizing 4 <c>aspect-ratio</c> (raw value, e.g. <c>1 / 1</c>).
    /// Honoured for in-flow block-level boxes with an auto block size, which
    /// derive their used height from their used width and this ratio
    /// (<see cref="CssBox.TryResolveAspectRatioBlockHeight"/>).</summary>
    public string AspectRatio { get; set; } = "auto";

    /// <summary>
    /// CSS Images 3 §4: the <b>natural (intrinsic) size</b> of an atomic inline-level box that is a
    /// replaced element sized from something other than a decoded image — currently a
    /// <c>&lt;canvas&gt;</c>, whose bitmap is its <c>width</c>/<c>height</c> content attributes
    /// (HTML §4.12.5, defaulting to 300×150). <see langword="null"/> for every other box, which is
    /// what keeps the replaced sizing path off for the overwhelming majority.
    /// </summary>
    /// <remarks>
    /// This is what separates a replaced box from an ordinary <c>inline-block</c> that merely has a
    /// <c>width</c> and a <c>height</c>: an axis the author left <c>auto</c> takes the natural size
    /// rather than shrink-to-fit, and the two axes stay tied by the natural ratio when
    /// <c>min-*</c>/<c>max-*</c> clamp one of them (CSS2.1 §10.4 — see
    /// <see cref="ReplacedBoxSizing"/>). The renderer sets it during style resolution; layout never
    /// derives it, and puts the zoom in where it uses it (<see cref="CssBox.ZoomNaturalSize"/>).
    /// </remarks>
    public SizeF? IntrinsicReplacedSize { get; set; }

    /// <summary>
    /// CSS Images 3 §5.5 <c>object-fit</c> — how a replaced element's content is scaled into its
    /// content box. Resolved at paint time by <see cref="IR.ObjectFitPlacement"/>; it moves and
    /// resizes the drawn content only, never the box, so layout does not read it.
    /// </summary>
    public string ObjectFit { get; set; } = "fill";

    /// <summary>
    /// CSS Images 3 §5.6 <c>object-position</c> — where that content sits inside the content box
    /// once <see cref="ObjectFit"/> has sized it.
    /// </summary>
    public string ObjectPosition { get; set; } = "50% 50%";

    /// <summary>
    /// CSS2.1 §9.2.1.1: set on an <b>inline</b> element's box that the block-inside-inline
    /// correction has blockified in order to break it around a block-level child. The element is
    /// still inline as far as CSS is concerned — the block-level <c>display</c> is an artefact of
    /// how the split is modelled — so it is not a containing block a percentage resolves against,
    /// any more than the anonymous blocks the same split creates are.
    /// </summary>
    /// <remarks>
    /// WPT <c>css-sizing/block-image-percentage-max-height-inside-inline</c> is exactly this shape:
    /// a <c>display: block</c> <c>&lt;img&gt;</c> inside a <c>&lt;span&gt;</c> inside a
    /// <c>height: 100px</c> <c>&lt;div&gt;</c>. Stopping at the blockified span made the image's
    /// <c>max-height: 100%</c> resolve against an indefinite block size, so §10.7 turned it into
    /// <c>none</c> and the image kept its 1000px height.
    /// </remarks>
    public bool IsBlockifiedInlineSplit { get; set; }

    public string InlineSize
    {
        get => _inlineSize;
        set
        {
            _inlineSize = value;
            _actualWidth = double.NaN;
            _actualHeight = double.NaN;
        }
    }

    public string BlockSize
    {
        get => _blockSize;
        set
        {
            _blockSize = value;
            _actualWidth = double.NaN;
            _actualHeight = double.NaN;
        }
    }

    public string BackgroundColor
    {
        get => ResolveCssVariables(_backgroundColor);
        set
        {
            // CSS2.1 §6.2.1: `inherit` resolves to the parent's computed value. Fold it into the
            // parent's already-cascaded BackgroundColor here (like FontSize) so a chain of
            // `background-color: inherit` boxes each inherits the resolved colour — otherwise the
            // literal `inherit` reaches GetActualColor, which folds an unrecognised value to opaque
            // black (WPT css-view-transitions nested tests inherit a colour through group wrappers).
            if (value != null && value.Equals("inherit", StringComparison.OrdinalIgnoreCase) && GetParent() is { } bgParent)
                value = bgParent.BackgroundColor;
            _backgroundColor = value ?? "transparent";
            _actualBackgroundColor = BColor.Empty;
        }
    }
    /// <remarks>
    /// The CSS Color 4 rewrite has to reach the gradient stops too, and a gradient's colours are
    /// never seen by <c>GetActualColor</c> — the paint walker parses the whole
    /// <c>linear-gradient(…)</c> string itself and resolves each stop with the canonical parser. A
    /// stop it cannot read is *dropped* rather than folded to black, so a single-stop
    /// <c>linear-gradient(to right in srgb, color(srgb none 0.5 0.5))</c> lost its only stop and
    /// painted nothing at all (WPT
    /// <c>css-images/gradient/gradient-single-stop-none-interpolation</c>). Normalising here hands
    /// the walker a stop list it already understands.
    /// </remarks>
    public string BackgroundImage
    {
        get
        {
            var value = ResolveCssVariables(_backgroundImage);
            return CssColor4.NormalizeColorFunctions(value, ResolveCurrentColorFor(value));
        }
        set => _backgroundImage = value;
    }

    /// <summary>
    /// This element's resolved <c>color</c>, but only when <paramref name="value"/> actually names
    /// <c>currentcolor</c> inside a colour function — resolving it unconditionally would run the
    /// colour cascade for every background image in the document, and does so at points in box
    /// construction where there is no layout environment to run it against. Null when there is
    /// nothing to resolve or no basis to resolve it. Overridden by <c>CssBox</c>; the base has no
    /// cascade to read.
    /// </summary>
    protected virtual string? ResolveCurrentColorFor(string? value) => null;

    /// <summary>The cheap half of <see cref="ResolveCurrentColorFor"/>, shared by the override: a
    /// value with no parenthesised <c>currentcolor</c> in it can never need one.</summary>
    private protected static bool MayNeedCurrentColor(string? value) =>
        !string.IsNullOrEmpty(value) &&
        value.IndexOf('(') >= 0 &&
        value.IndexOf("currentcolor", StringComparison.OrdinalIgnoreCase) >= 0;

    public string BackgroundPosition { get; set; } = "0% 0%";
    public string BackgroundRepeat { get; set; } = "repeat";
    public string BackgroundAttachment { get; set; } = "scroll";
    public string BackgroundOrigin { get; set; } = "padding-box";
    public string BackgroundSize { get; set; } = "auto";
    public string BackgroundGradient { get; set; } = "none";
    public string BackgroundGradientAngle { get; set; } = "90";

    // CSS Animations §3: Animation properties for static keyframe resolution.
    public string AnimationName { get; set; } = "none";
    public string AnimationDuration { get; set; } = "0s";
    public string AnimationTimingFunction { get; set; } = "ease";
    public string AnimationDelay { get; set; } = "0s";
    public string AnimationIterationCount { get; set; } = "1";
    public string AnimationDirection { get; set; } = "normal";
    public string AnimationFillMode { get; set; } = "none";
    public string AnimationPlayState { get; set; } = "running";

    public string Color
    {
        get { return ResolveCssVariables(_color); }
        set
        {
            _color = value;
            _actualColor = BColor.Empty;
            ColorSpecified = true;
        }
    }

    /// <summary>
    /// Whether a declaration set this box's <c>color</c>, as opposed to the box taking its
    /// parent's through <see cref="InheritStyle"/>. Every specified route writes through the
    /// <see cref="Color"/> setter — the cascade projection, the shorthand expansion and the
    /// presentation attributes (<c>&lt;font color&gt;</c>, <c>text=</c>) — while inheritance
    /// assigns <c>_color</c> directly, which is what makes the setter a reliable place to record
    /// it. Read by <see cref="TablesInheritColorFromBodyQuirk"/>, which may only replace a colour
    /// the box inherited.
    /// </summary>
    internal bool ColorSpecified { get; private set; }

    /// <summary>
    /// Replaces the box's inherited <c>color</c> without marking it specified — the write
    /// inheritance itself would have made, had it come from somewhere else.
    /// </summary>
    internal void SetInheritedColor(string value)
    {
        _color = value;
        _actualColor = BColor.Empty;
    }

    /// <summary>The initial value of <c>color</c> — what a box that inherited nothing carries.</summary>
    internal const string InitialColor = "black";

    public string Content { get; set; } = "normal";
    public string Display
    {
        get => _display;
        set
        {
            // The boxes of a ruby are inline ones to everything but RubyBoxes.
            (_display, RubyRole) = value switch
            {
                "ruby" => ("inline", RubyRole.Container),
                "ruby-text" => ("inline", RubyRole.Annotation),
                "ruby-base" or "ruby-base-container" or "ruby-text-container" => ("inline", RubyRole.None),
                _ => (value, RubyRole.None),
            };
        }
    }

    private string _display = "inline";

    /// <summary>What the box is in a ruby, by its <c>display</c>.</summary>
    internal RubyRole RubyRole { get; private set; }

    /// <summary>
    /// Whether the box is over or under its base in a ruby, and takes no room in its text (<see cref="RubyLine"/>).
    /// </summary>
    internal bool IsRubyAnnotation { get; set; }

    /// <summary>Whether the box is in the base of an annotation, and stays on one line with it.</summary>
    internal bool IsUnbrokenRubyBase { get; set; }

    /// <summary>The base of an annotation has this.</summary>
    internal RubyColumn? RubyColumn { get; set; }

    /// <summary><c>ruby-position</c> (CSS Ruby 1 §4.1): over the text, or under it.</summary>
    public string RubyPosition { get; set; } = "over";

    /// <summary><c>ruby-align</c> (CSS Ruby 1 §4.3): where the room goes beside the narrower of a base and its annotation.</summary>
    public string RubyAlign { get; set; } = "space-around";

    public string Direction { get; set; } = "ltr";
    // CSS Basic UI 'appearance'. Defaults to "auto" so a UA-styled control (e.g. a list box) keeps its
    // native rendering unless the author opts out with 'appearance: none'.
    public string Appearance { get; set; } = "auto";
    public string EmptyCells { get; set; } = "show";
    public string CaptionSide { get; set; } = "top";
    public string Float { get; set; } = "none";
    public string Clear { get; set; } = "none";
    public string Position { get; set; } = "static";

    // CSS Viewport `zoom`: the cascaded per-element zoom factor, surfaced on the box for the native zoom
    // model (HtmlBridge complexity-reduction roadmap Phase 5, the CSS-`zoom`/visual-viewport endgame).
    // Populated by CssUtils.SetPropertyValue from the declared cascade; consumed only when
    // NativeZoom.Enabled (via EffectiveZoom), so it is inert by default and the HtmlBridge serialization
    // bake continues to carry zoom as it does today. Initial value `normal` (== factor 1).
    public string Zoom { get; set; } = "normal";

    /// <summary>
    /// This box's specified <c>zoom</c> as a positive factor: a number (<c>zoom: 2</c>), a percentage
    /// (<c>zoom: 150%</c> → 1.5), or 1.0 for the initial/<c>normal</c>/<c>inherit</c>/unparseable value.
    /// Not itself inherited — each element has its own zoom; the multiplicative compounding across
    /// ancestors is expressed by <see cref="EffectiveZoom"/>.
    /// </summary>
    internal double OwnZoom
    {
        get
        {
            var z = Zoom?.Trim();
            if (string.IsNullOrEmpty(z)
                || z.Equals("normal", System.StringComparison.OrdinalIgnoreCase)
                || z.Equals("inherit", System.StringComparison.OrdinalIgnoreCase))
                return 1.0;
            if (z.EndsWith('%')
                && double.TryParse(z[..^1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var pct)
                && pct > 0)
                return pct / 100.0;
            if (double.TryParse(z, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var num) && num > 0)
                return num;
            return 1.0;
        }
    }

    /// <summary>
    /// The compounded (effective) zoom applied to this box's used values: the product of this box's own
    /// <see cref="OwnZoom"/> and every ancestor's, per CSS <c>zoom</c> (the factor compounds down the
    /// tree). Always <c>1.0</c> unless <see cref="NativeZoom.Enabled"/>, so the engine is zoom-neutral by
    /// default and this foundation is inert until the used-value increments consume it.
    /// </summary>
    public double EffectiveZoom =>
        !NativeZoom.Enabled ? 1.0 : (GetParent()?.EffectiveZoom ?? 1.0) * GetZoomInParent();

    /// <summary>
    /// What this box's <see cref="EffectiveZoom"/> is over that of its parent: <see cref="OwnZoom"/>, except where the
    /// box tree makes two boxes, one in the other, of one element.
    /// </summary>
    protected virtual double GetZoomInParent() => OwnZoom;

    /// <summary>
    /// The CSS <em>computed</em> font size in points — unaffected by <c>zoom</c> (which scales only used
    /// values, CSS Viewport). Relative font sizes and inheritance resolve against this, so the ancestor zoom
    /// is applied exactly once (via <see cref="EffectiveZoom"/>) to the <em>used</em> size
    /// (<see cref="ActualFont"/>.Size) rather than compounding through the font-size chain.
    /// </summary>
    internal double ComputedFontSizePoints
    {
        get
        {
            if (string.IsNullOrEmpty(_fontSize))
                return CssConstants.FontSize;

            double size = KeywordFontSizePoints(_fontSize) is { } keywordSize
                ? keywordSize * _fontSizeScale
                : ResolveFontSize(_fontSize, _fontSizeBasis, _fontSizeRoot);

            // CSS 2.1 §15.4: font-size: 0 results in a zero-size em box.
            // Use a tiny positive value so the font object remains valid
            // while producing near-zero word dimensions in the layout engine.
            return size <= 0 ? 0.001 : size;
        }
    }

    /// <summary>
    /// The size, in points, that an absolute-size keyword stands for in this box's font family, or <c>null</c> for
    /// anything else.
    /// </summary>
    /// <remarks>
    /// CSS Fonts 4 §2.5 leaves the sizes to browsers, and lets them differ per generic family. These are Chromium's. It
    /// makes <c>medium</c> 13px for monospace where it is 16px for other text, so <c>code</c>, <c>kbd</c>, <c>samp</c> and
    /// <c>tt</c> in 16px text are 13px; a keyword size reaches them through inheritance, which copies the keyword. That is
    /// no fixed ratio: <c>small</c> is 12px there and not 10.6px, and 10px in quirks mode. Chromium does this for the
    /// single generic family alone, which is why pages write <c>monospace, monospace</c> to opt out, and not for a size
    /// given as a length.
    /// <para>
    /// The style engine in Broiler.CSS resolves lengths in <c>em</c> by the same table (<c>KeywordFontSizes</c> in
    /// <c>CssStyleEngine</c>). A size that changes here has to change there.
    /// </para>
    /// </remarks>
    private double? KeywordFontSizePoints(string fontSize)
    {
        (double Px, double MonospacePx, double QuirksMonospacePx)? sizes = fontSize switch
        {
            CssConstants.XXSmall => (9, 9, 9),
            CssConstants.XSmall => (10, 10, 9),
            CssConstants.Small => (13, 12, 10),
            CssConstants.Medium => (16, 13, 13),
            CssConstants.Large => (18, 16, 16),
            CssConstants.XLarge => (24, 20, 20),
            CssConstants.XXLarge => (32, 26, 26),
            XXXLarge or WebkitXXXLarge => (48, 39, 40),
            _ => null,
        };

        if (sizes is not { } size)
            return null;

        double px = size.Px;
        if (string.Equals(FontFamily?.Trim(), CssConstants.Monospace, StringComparison.OrdinalIgnoreCase))
        {
            // To know the mode takes a walk to the root, so it is asked for only where it makes a difference.
            px = size.MonospacePx != size.QuirksMonospacePx && this is CssBox { DocumentQuirksMode: true }
                ? size.QuirksMonospacePx
                : size.MonospacePx;
        }

        return px * CssMetrics.PxToPt;
    }

    /// <summary>The one absolute-size keyword of the standard that <see cref="CssConstants"/> does not have.</summary>
    private const string XXXLarge = "xxx-large";

    /// <summary>The older name of <see cref="XXXLarge"/>. Chromium still takes it, and Broiler.CSS lets it through.</summary>
    private const string WebkitXXXLarge = "-webkit-xxx-large";

    /// <summary>
    /// <c>font-size: math</c> (MathML Core §the-math-script-level-property, CSS Fonts 4).
    /// <para>
    /// It computes to the inherited size scaled by the math scaling factor, and that factor is
    /// driven entirely by a <em>change</em> in <c>math-depth</c> — with no change it is 1, so the
    /// keyword is exactly <c>1em</c>. Broiler models no math depth, so the keyword is always that.
    /// </para>
    /// <para>
    /// Without an arm of its own the keyword fell through to the length parser, which reads an unrecognised
    /// token as <c>0</c>, and the zero clamp turned that into a 0.001pt font — so it did not merely
    /// fail to scale, it collapsed the element and everything under it. WPT
    /// <c>css/css-fonts/math-script-level-and-math-style/font-size-math-001.tentative</c> (issue
    /// #1538 problem 30) nests it inside a chain of relative sizes precisely to catch that: its
    /// reference is the same document with <c>math</c> written as <c>1em</c>.
    /// </para>
    /// </summary>
    private const string MathFontSize = "math";

    /// <summary>
    /// What <c>smaller</c> and <c>larger</c> make of the size of the parent: browsers divide and multiply it by 1.2
    /// (CSS Fonts 4 §2.5).
    /// </summary>
    private static double ScaleFontSize(string keyword, double size) =>
        keyword == CssConstants.Smaller ? size / 1.2 : size * 1.2;

    /// <summary>
    /// Whether a font size may be relative to that of the parent or of the root. Every calculation counts as one.
    /// </summary>
    private static bool IsRelativeFontSize(string fontSize) =>
        fontSize is CssConstants.Smaller or CssConstants.Larger or MathFontSize
        || fontSize.Contains('(')
        || fontSize.EndsWith('%')
        || HasFontRelativeUnit(fontSize)
        || MayBeInRootEms(fontSize);

    /// <summary>
    /// Whether the font size depends on the viewport, by its own units or by those of the size it is relative to. The
    /// units of the viewport are the only ones with a <c>v</c> in them.
    /// </summary>
    private bool IsFontSizeRelativeToViewport => _fontSizeBasis is not null || _fontSize.Contains('v');

    /// <summary>
    /// What a font size other than an absolute-size keyword is in points, where it is relative to that of
    /// <paramref name="parent"/> and, in <c>rem</c>, of <paramref name="root"/>, or to the initial one for null.
    /// </summary>
    private static double ResolveFontSize(string fontSize, CssBoxProperties? parent, CssBoxProperties? root)
    {
        double parentSize = parent?.ComputedFontSizePoints ?? CssConstants.FontSize;

        return fontSize switch
        {
            CssConstants.Smaller or CssConstants.Larger => ScaleFontSize(fontSize, parentSize),
            MathFontSize => parentSize,

            // To a tenth of a point, which makes the .83em that Broiler.HTML gives <small> the 13.3px of `smaller`.
            _ when fontSize.EndsWith("em", StringComparison.Ordinal) && new CssLength(fontSize) is { Unit: CssUnit.Em } ems =>
                ems.ConvertEmToPoints(parentSize).Number,
            _ => ResolveFontSizeLengthToPoints(fontSize, parentSize, root?.GetEmHeightAsRoot()),
        };
    }

    /// <summary>
    /// A <c>font-size</c> length as a point count, resolved against a parent size also given in
    /// points.
    /// </summary>
    /// <remarks>
    /// The layout font is built at a point size, so this resolution has to end in points; it gets
    /// there by resolving the length in CSS pixels — the unit every entry in the parser's unit
    /// table is expressed in — and converting once at the end.
    /// <para>
    /// Asking the parser for points instead only ever worked for <c>px</c>, the single unit whose
    /// table entry consults that flag. Every other absolute unit came back in pixels and was then
    /// read as points, so it landed <c>96/72</c> too large: <c>1rem</c> drew at 21.3px rather than
    /// 16, and with it every <c>rem</c>-sized element on a page that sizes its type that way — on
    /// <c>www.mediawiki.org</c>, which sizes all of it that way, every line of the article broke a
    /// third of the way early. <c>em</c>, <c>%</c> and the other font-relative units were right
    /// only because their basis was passed in already-resolved, and they stay right here: the
    /// basis is converted with them.
    /// </para>
    /// </remarks>
    private static double ResolveFontSizeLengthToPoints(string fontSize, double parentSizePoints, double? rootEmHeight)
    {
        double parentSizePx = parentSizePoints * CssMetrics.PtToPx;

        double px = CssLengthParser.ParseLength(
            fontSize, parentSizePx, parentSizePx, null, fontAdjust: false, returnPoints: false, rootEmFactor: rootEmHeight);

        return px * CssMetrics.PxToPt;
    }

    // CSS Anchor Positioning: the cascaded values are surfaced on the box so the
    // layout engine's anchor-placement post-pass can read them (HtmlBridge
    // complexity-reduction roadmap Phase 5 item 3, P5.8b). They are populated by
    // CssUtils.SetPropertyValue from the declared cascade like any other longhand;
    // the engine does not yet consume them (that is gated behind the P5.8c post-pass).
    public string AnchorName { get; set; } = "none";
    public string PositionAnchor { get; set; } = "auto";
    public string PositionArea { get; set; } = "none";
    public string PositionTry { get; set; } = "normal";
    public string PositionTryFallbacks { get; set; } = "none";
    public string PositionTryOrder { get; set; } = "normal";
    // Default "normal" is a sentinel for UNSET (the cascade only emits position-visibility
    // when authored, since it is not in CssComputedDefaults). It lets the visibility pass
    // distinguish an unset target — which, when it has position-area + position-anchor, takes
    // an implicit "anchors-visible" (the position-visibility-initial reftest) — from an
    // explicit "always" (position-visibility-remove-anchors-visible), which must never hide.
    public string PositionVisibility { get; set; } = "normal";

    /// <summary>
    /// Runtime flag set by the native anchor post-pass' <c>position-visibility</c> resolution
    /// (P5.8d.2b) to suppress an anchor-positioned box whose anchor is not visible (scrolled out
    /// of an intervening clip container, <c>visibility:hidden</c>, or — for <c>anchors-valid</c> —
    /// missing). Unlike <c>display:none</c> it is applied <em>after</em> layout, so the box keeps
    /// its geometry but <see cref="Broiler.Layout.IR.FragmentTreeBuilder"/> excludes it (and its
    /// subtree) from the paint fragment tree. Not a CSS property — never cascaded or copied.
    /// </summary>
    public bool PositionHidden { get; set; }

    /// <summary>
    /// Runtime flag marking a <c>&lt;foreignObject&gt;</c> box that
    /// <see cref="SvgForeignObjectBoxes"/> has already lifted out of its hidden SVG subtree and
    /// placed. The placement folds the ancestor <c>translate()</c> chain into the box's own
    /// <c>left</c>/<c>top</c> and re-parents the box onto the viewport, so those ancestors are no
    /// longer above it — running the pass a second time would recompute the offset as zero and move
    /// the box. This is what makes the pass idempotent. Not a CSS property — never cascaded or
    /// copied.
    /// </summary>
    public bool SvgForeignObjectPlaced { get; set; }

    public string LineHeight
    {
        get { return _lineHeight; }
        set
        {
            // CSS2.1 §10.8: Preserve "normal" and "inherit" keywords as-is
            if (string.IsNullOrEmpty(value) || value == "normal" || value == "inherit")
            {
                _lineHeight = value ?? "normal";
                return;
            }

            // Unitless numbers (line-height: <number>) should be treated as a
            // multiplier of the element's font-size. Store as "Nem" so
            // ActualLineHeight resolves with the correct em factor at layout time,
            // avoiding precision loss from premature conversion at parse time
            // (CSS2.1 §10.8.1).
            if (!value.EndsWith("px", StringComparison.OrdinalIgnoreCase) &&
                !value.EndsWith("pt", StringComparison.OrdinalIgnoreCase) &&
                !value.EndsWith("em", StringComparison.OrdinalIgnoreCase) &&
                !value.EndsWith("ex", StringComparison.OrdinalIgnoreCase) &&
                !value.EndsWith("rem", StringComparison.OrdinalIgnoreCase) &&
                !value.EndsWith("cm", StringComparison.OrdinalIgnoreCase) &&
                !value.EndsWith("mm", StringComparison.OrdinalIgnoreCase) &&
                !value.EndsWith("in", StringComparison.OrdinalIgnoreCase) &&
                !value.EndsWith("pc", StringComparison.OrdinalIgnoreCase) &&
                !value.EndsWith('%') &&
                double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out _))
            {
                _lineHeight = value + "em";
                return;
            }

            // CSS2.1 §10.8: For explicit length values (px, em, pt, etc.),
            // store the raw value and let ActualLineHeight resolve it at
            // layout time when the element's font-size is finalized.
            _lineHeight = value;
        }
    }

    public string VerticalAlign { get; set; } = "baseline";

    public string TextIndent
    {
        get { return _textIndent; }
        set { _textIndent = value; }
    }

    public string TextAlign { get; set; } = string.Empty;

    // CSS Text 4 §text-align-last: alignment of the block's last line (and lines
    // ending in a forced break).  Inherited; initial 'auto' (follows text-align,
    // except a justified block leaves its last line start-aligned).
    public string TextAlignLast { get; set; } = string.Empty;

    public string TextDecoration { get; set; } = string.Empty;
    public string TextDecorationStyle { get; set; } = "solid";

    /// <summary><c>text-decoration-thickness</c> (CSS Text Decoration 4 §2.4).</summary>
    public string TextDecorationThickness { get; set; } = CssConstants.Auto;

    /// <summary>The thickness in pixels. Null for <c>auto</c> and <c>from-font</c>, which are up to the font.</summary>
    internal double? ActualTextDecorationThickness =>
        TextDecorationThickness is CssConstants.Auto or "from-font" ? null : Math.Max(0, UsedSpacing(TextDecorationThickness, null));

    /// <summary><c>text-underline-offset</c> (CSS Text Decoration 4 §2.8), which is inherited.</summary>
    public string TextUnderlineOffset
    {
        get => _textUnderlineOffset;
        set => (_textUnderlineOffset, _underlineOffsetDeclarer) = (value, null);
    }

    /// <summary>How far below the baseline an underline begins, in pixels. Null for <c>auto</c>.</summary>
    internal double? ActualTextUnderlineOffset =>
        TextUnderlineOffset == CssConstants.Auto ? null : UsedSpacing(TextUnderlineOffset, _underlineOffsetDeclarer);

    public string TextDecorationColor
    {
        get => _textDecorationColor;
        set
        {
            _textDecorationColor = value;
            _actualTextDecorationColor = BColor.Empty;
        }
    }
    public string WhiteSpace { get; set; } = "normal";

    /// <summary>
    /// <c>text-wrap-style</c> (CSS Text 4 §6.3). Only <c>balance</c> makes a difference (<see cref="BalancedLines"/>).
    /// </summary>
    public string TextWrapStyle { get; set; } = "auto";

    /// <summary>
    /// CSS Overflow 4 §5 <c>line-clamp</c>: the shorthand that clamps a block
    /// container to a number of lines. <c>none</c> (the initial value) does not
    /// clamp; a positive integer sets <c>max-lines</c> to that count,
    /// <c>block-ellipsis</c> to <c>auto</c> and <c>continue</c> to
    /// <c>discard</c>. Not inherited — the clamp applies to the block container
    /// it is set on, and the lines it counts are the ones in that container's
    /// own block formatting context (including those of its descendants).
    /// </summary>
    public string LineClamp { get; set; } = CssConstants.None;

    /// <summary>
    /// CSS Overflow 3 §6 <c>-webkit-line-clamp</c>: the legacy WebKit spelling.
    /// It clamps only when the box is a legacy <c>-webkit-box</c> /
    /// <c>-webkit-inline-box</c> whose <c>-webkit-box-orient</c> is vertical —
    /// unlike <see cref="LineClamp"/>, which needs no such opt-in. See
    /// <see cref="CssBox.ResolveLineClamp"/>.
    /// </summary>
    public string WebkitLineClamp { get; set; } = CssConstants.None;

    /// <summary>
    /// CSS Overflow 4 §5 <c>max-lines</c>: the longhand <see cref="LineClamp"/>
    /// expands to. Set on its own it clamps the line count without implying an
    /// ellipsis, so <see cref="BlockEllipsis"/> stays at its own initial value.
    /// </summary>
    public string MaxLines { get; set; } = CssConstants.None;

    /// <summary>
    /// CSS Overflow 4 §4 <c>block-ellipsis</c>: what to place at the end of the
    /// last line a clamp keeps. <c>none</c> places nothing, <c>auto</c> places
    /// U+2026 HORIZONTAL ELLIPSIS, and a <c>&lt;string&gt;</c> places that
    /// string. Inherited, per spec.
    /// </summary>
    public string BlockEllipsis { get; set; } = CssConstants.None;

    /// <summary>
    /// The legacy <c>-webkit-box-orient</c>: <c>horizontal</c>/<c>inline-axis</c>
    /// (the initial value) stacks a <c>-webkit-box</c>'s children along the
    /// inline axis, <c>vertical</c>/<c>block-axis</c> along the block axis.
    /// Inherited, matching the original WebKit property, and read both when
    /// approximating the legacy box display and when deciding whether
    /// <see cref="WebkitLineClamp"/> applies.
    /// </summary>
    public string WebkitBoxOrient { get; set; } = "horizontal";

    /// <summary>
    /// The legacy display keyword (<c>-webkit-box</c> / <c>-webkit-inline-box</c>)
    /// this box's <see cref="Display"/> was mapped from, or <c>null</c>. Kept
    /// because the mapping depends on <see cref="WebkitBoxOrient"/>, which the
    /// cascade often applies after <c>display</c>, and because
    /// <see cref="CssBox.ResolveLineClamp"/> needs to know the box opted into the
    /// legacy <c>-webkit-line-clamp</c> after the keyword itself is gone.
    /// </summary>
    public string? LegacyWebkitBoxDisplay { get; set; }

    /// <summary>
    /// Set by <see cref="CssBox.ApplyLineClamp"/> on a box whose content was
    /// entirely discarded by a line clamp. The fragment tree skips such a box
    /// and its subtree, so nothing it would have painted — text, background,
    /// border — reaches the display list, which is what <c>continue: discard</c>
    /// asks for. Layout still ran for it: the clamp is applied after the
    /// container's children are laid out, because the line count it cuts on is
    /// only known then.
    /// </summary>
    public bool ClampedAway { get; set; }

    /// <summary>
    /// CSS Text 3 §2.1 <c>text-transform</c>. An inherited property applied to a
    /// box's text when its words are parsed (see <see cref="CssBox.ParseToWords"/>).
    /// The default <c>none</c> leaves text unchanged.
    /// </summary>
    public string TextTransform { get; set; } = "none";

    public string Visibility { get; set; } = "visible";

    /// <summary>
    /// <c>pointer-events</c>, which is inherited. With <c>none</c> the box gets no clicks: they go to what is behind it.
    /// Layout does not read it; who looks for what is at a point does.
    /// </summary>
    public string PointerEvents { get; set; } = "auto";

    /// <summary>
    /// CSS Image Animation 1 <c>image-animation</c>: whether the animated images this box paints
    /// advance with the document's timeline (<c>normal</c>, the initial value), hold the frame
    /// they had reached (<c>paused</c>), or reset to the first one (<c>stopped</c>). Inherited,
    /// so setting it on the root governs the whole document unless a descendant overrides it.
    /// Read by <see cref="CssBox.ImagePresentationTime"/>, which is what the box's image loads
    /// are pinned to.
    /// </summary>
    public string ImageAnimation { get; set; } = "normal";

    public string WordSpacing
    {
        get { return _wordSpacing; }
        set
        {
            _wordSpacing = value;
            _wordSpacingDeclarer = null;
        }
    }

    public string LetterSpacing
    {
        get { return _letterSpacing; }
        set
        {
            _letterSpacing = value;
            _letterSpacingDeclarer = null;
        }
    }

    public string WordBreak { get; set; } = "normal";
    public string OverflowWrap { get; set; } = "normal";
    public string LineBreak { get; set; } = "auto";
    public string TextOrientation { get; set; } = "mixed";
    public string Opacity { get; set; } = "1";
    public string ZIndex { get; set; } = CssConstants.Auto;

    // CSS Position 4 §top-layer: non-null when this box is in the top layer (an open modal
    // <dialog>, an open popover, or a synthesized ::backdrop). Projected onto
    // Fragment.TopLayerOrder so the paint lifts it above ordinary stacking. Carries the order for
    // boxes the renderer *generates* (a native ::backdrop has no element to hold the
    // data-broiler-top-layer attribute FragmentTreeBuilder reads for stamped elements); null for
    // ordinary boxes, which stack normally.
    public int? TopLayerOrder { get; set; }

    // The shadow shorthands carry a <color> the paint walker parses out of the whole string rather
    // than through GetActualColor, so they need the same CSS Color 4 rewrite BackgroundImage does.
    public string BoxShadow
    {
        get => CssColor4.NormalizeColorFunctions(_boxShadow, ResolveCurrentColorFor(_boxShadow));
        set => _boxShadow = value;
    }

    public string TextShadow
    {
        get => CssColor4.NormalizeColorFunctions(_textShadow, ResolveCurrentColorFor(_textShadow));
        set => _textShadow = value;
    }

    private string _boxShadow = "none";
    private string _textShadow = "none";
    public string MixBlendMode { get; set; } = "normal";
    public string BackgroundBlendMode { get; set; } = "normal";
    public string Filter { get; set; } = "none";
    public string Isolation { get; set; } = "auto";
    public string BoxSizing { get; set; } = "content-box";

    public string BackgroundClip
    {
        get
        {
            if (_backgroundClip.Equals("inherit", StringComparison.OrdinalIgnoreCase) && GetParent() is { } bgParent)
                return bgParent.BackgroundClip;

            return _backgroundClip;
        }
        set
        {
            _backgroundClip = value ?? "border-box";
        }
    }

    public string ClipPath
    {
        get => _clipPath;
        set => _clipPath = value ?? "none";
    }

    /// <summary>
    /// CSS 2.1 §11.1.2 <c>clip</c>, as written: <c>auto</c>, or
    /// <c>rect(&lt;top&gt;, &lt;right&gt;, &lt;bottom&gt;, &lt;left&gt;)</c> — the legacy spelling
    /// of a rectangular clip on an absolutely positioned element's border box.
    /// <see cref="Broiler.Layout.IR.ClipRect"/> resolves it against that box.
    /// </summary>
    public string Clip
    {
        get => _clip;
        set => _clip = value ?? "auto";
    }

    /// <summary>
    /// CSS Containment Module Level 2: the <c>contain</c> property.
    /// Values include <c>none</c>, <c>strict</c>, <c>content</c>,
    /// <c>size</c>, <c>layout</c>, <c>style</c>, <c>paint</c>,
    /// or a space-separated combination of the last four keywords.
    /// Used by background propagation (CSS Backgrounds §2.11.1):
    /// <c>contain: paint</c> on html or body suppresses canvas
    /// background propagation.
    /// </summary>
    public string Contain { get; set; } = "none";

    /// <summary>
    /// CSS Conditional 5 §2.1: <c>container-type</c>, which says what <c>@container</c> queries can ask of
    /// the box. Layout reads it for the containment that comes with <c>inline-size</c> and <c>size</c>: see
    /// <see cref="CssBox.AppliesInlineSizeContainment"/>.
    /// </summary>
    public string ContainerType { get; set; } = "normal";

    /// <summary>
    /// CSS Sizing 4 §5: <c>contain-intrinsic-width</c> — the size a size-contained box reports as
    /// its intrinsic inline extent in a horizontal writing mode, standing in for the contents that
    /// containment made unobservable. <c>none</c> (the initial value) leaves that extent at zero.
    /// </summary>
    /// <remarks>
    /// Only read when size containment actually applies; without it a box is sized by its contents
    /// and this says nothing. The <c>auto</c> prefix of the grammar (<c>auto &lt;length&gt;</c>) is
    /// parsed and dropped: it asks for the element's *last remembered size* when it has been
    /// rendered before, which needs the skipped-contents bookkeeping <c>content-visibility: auto</c>
    /// would bring, and the stated length is what the spec falls back to until then — the only
    /// state a still render ever observes.
    /// </remarks>
    public string ContainIntrinsicWidth
    {
        get => ResolveContainIntrinsicAxis(_containIntrinsicWidth, isWidth: true);
        set => _containIntrinsicWidth = value;
    }

    /// <summary>CSS Sizing 4 §5: <c>contain-intrinsic-height</c>; see <see cref="ContainIntrinsicWidth"/>.</summary>
    public string ContainIntrinsicHeight
    {
        get => ResolveContainIntrinsicAxis(_containIntrinsicHeight, isWidth: false);
        set => _containIntrinsicHeight = value;
    }

    /// <summary>
    /// Picks the <c>contain-intrinsic-*</c> value for one axis of the frame the box is laid out
    /// in, following <see cref="ResolvePhysicalSize"/> rather than
    /// <see cref="ResolvePhysicalBound"/>.
    /// </summary>
    /// <remarks>
    /// The distinction is the vertical-flow prototype's logical frame: a transposed box is laid out
    /// horizontally with its <em>inline</em> extent as the frame width and its <em>block</em> extent
    /// as the frame height, and the rotation swaps them into physical space afterwards. These values
    /// are consumed by the sizing code inside that frame — the shrink-to-fit width in
    /// <c>GetMinMaxWidth</c>, the atomic-inline height in <c>FlowInlineBlock</c> — so they have to
    /// arrive in frame terms, exactly as <c>Width</c> and <c>Height</c> do. Mapping them the way
    /// <c>min-width</c> is mapped instead put <c>contain-intrinsic-inline-size</c> on the physical
    /// width and the rotation then turned it into the height (WPT
    /// <c>contain-intrinsic-size-logical-003</c>'s eight <c>vertical-lr</c> cases come out
    /// transposed).
    /// </remarks>
    private string ResolveContainIntrinsicAxis(string physical, bool isWidth)
    {
        static bool Declared(string value) => !string.IsNullOrEmpty(value);

        if (IsVerticalWritingMode(WritingMode)
            && VerticalFlowPrototype.Enabled
            && WillBeVerticalTransposed())
        {
            string frameLogical = isWidth ? ContainIntrinsicInlineSize : ContainIntrinsicBlockSize;
            if (Declared(frameLogical))
                return frameLogical;

            string swappedPhysical = isWidth ? _containIntrinsicHeight : _containIntrinsicWidth;
            return Declared(swappedPhysical) ? swappedPhysical : physical;
        }

        if (Declared(physical))
            return physical;

        bool vertical = IsVerticalWritingMode(WritingMode);
        string logical = isWidth
            ? (vertical ? ContainIntrinsicBlockSize : ContainIntrinsicInlineSize)
            : (vertical ? ContainIntrinsicInlineSize : ContainIntrinsicBlockSize);

        return Declared(logical) ? logical : physical;
    }

    /// <summary>
    /// CSS Sizing 4 §5: the flow-relative spellings, stored on their own for the same reason
    /// <see cref="MinBlockSize"/> is — which physical axis each names depends on the writing mode,
    /// and the mode is not settled while the cascade is applying declarations. Empty means
    /// undeclared, which is what lets the physical longhand above win when both are absent.
    /// </summary>
    public string ContainIntrinsicInlineSize { get; set; } = "";

    /// <summary>CSS Sizing 4 §5: <c>contain-intrinsic-block-size</c>; see <see cref="ContainIntrinsicInlineSize"/>.</summary>
    public string ContainIntrinsicBlockSize { get; set; } = "";

    // Empty rather than "none" so an undeclared physical longhand can be told from a declared
    // `none`, which is what lets a flow-relative one win the lookup above. Both read as zero.
    private string _containIntrinsicWidth = "";
    private string _containIntrinsicHeight = "";

    /// <summary>
    /// CSS Color Adjust Module Level 1: the <c>color-scheme</c> property.
    /// A space-separated list of the color schemes the element can render in
    /// (<c>normal</c>, <c>light</c>, <c>dark</c>, optionally prefixed by
    /// <c>only</c>). Used by canvas background painting (CSS Color Adjust
    /// §2.3): when the root's used color scheme is <c>dark</c>, the canvas is
    /// painted the UA dark backdrop colour rather than white.
    /// </summary>
    public string ColorScheme { get; set; } = "normal";

    /// <summary>
    /// CSS Containment Module Level 2: the <c>content-visibility</c> property.
    /// Values: <c>visible</c> (default), <c>hidden</c>, <c>auto</c>.
    /// <c>hidden</c> skips the element's contents (they are not painted and are
    /// subject to layout/size containment), while the element's own box —
    /// background, border, and box-model size — still renders.
    /// </summary>
    public string ContentVisibility { get; set; } = "visible";
    public string Transform { get; set; } = "none";

    /// <summary>
    /// CSS Transforms 1 §8: <c>transform-origin</c> — the point <see cref="Transform"/> is applied
    /// about, relative to the box's border box. The initial value is the box's centre.
    /// </summary>
    /// <remarks>
    /// Kept as the declaration rather than a resolved point, because the point depends on the used
    /// border box and that is not settled while the cascade is applying declarations.
    /// <see cref="IR.CssTransformOrigin"/> resolves it once the box has one.
    /// </remarks>
    public string TransformOrigin { get; set; } = "50% 50%";

    /// <summary>
    /// CSS Will Change Module Level 1: the <c>will-change</c> property. A
    /// comma-separated hint list (<c>auto</c> by default). Consumed only by the
    /// native anchor-placement containing-block resolution: <c>will-change: transform</c>
    /// (and other values that would create one) establishes a containing block for
    /// absolutely-positioned descendants — see
    /// <see cref="CssBox.EstablishesNonPositionAbsPosContainingBlock"/>. No other layout
    /// or paint behaviour reads it today.
    /// </summary>
    public string WillChange { get; set; } = "auto";

    public string FlexDirection { get; set; } = "row";
    public string FlexGrow { get; set; } = "0";
    public string FlexShrink { get; set; } = "1";
    public string FlexBasis { get; set; } = "auto";
    public string FlexWrap { get; set; } = "nowrap";

    /// <summary>
    /// CSS Display §3 / Flexbox §5.4 <c>order</c>: an integer (initial <c>0</c>) that places a flex
    /// or grid item into an ordinal group. Items are laid out and painted in <em>order-modified
    /// document order</em> — ascending <c>order</c>, document order within a group — rather than
    /// plain document order.
    /// </summary>
    public string Order { get; set; } = "0";

    // CSS Box Alignment §8: the initial value of justify-content is 'normal',
    // not 'flex-start'. In a flex container 'normal' behaves as 'flex-start'
    // (packed at the main-start edge), so flex layout is unchanged; in a grid
    // container 'normal' triggers the default stretch of auto tracks, which
    // 'flex-start' (a packing distribution) suppresses.
    public string JustifyContent { get; set; } = "normal";
    public string JustifyItems { get; set; } = "normal";
    public string AlignItems { get; set; } = "stretch";
    public string AlignContent { get; set; } = "normal";
    public string JustifySelf { get; set; } = "auto";
    public string AlignSelf { get; set; } = "auto";
    public string UnicodeBidi { get; set; } = "normal";
    public string WritingMode
    {
        get => _writingMode;
        set
        {
            _writingMode = value;
            _actualWidth = double.NaN;
            _actualHeight = double.NaN;
            _actualMaxWidth = double.NaN;
            _actualMinWidth = double.NaN;
        }
    }
    public string ColumnCount { get; set; } = "auto";
    public string ColumnWidth { get; set; } = "auto";
    public string ColumnFill { get; set; } = "balance";
    public string RowGap { get; set; } = "normal";
    public string ColumnGap { get; set; } = "normal";
    public string BreakInside { get; set; } = "auto";
    public string GridRow { get; set; } = "auto";
    public string GridColumn { get; set; } = "auto";
    // CSS Grid Level 1 §7/§8: explicit track lists and implicit-track/flow
    // controls consumed by the definite-track grid layout pass
    // (CssBoxGrid.TryApplyGridTrackLayout). "none"/empty means no explicit grid.
    public string GridTemplateColumns { get; set; } = "none";
    public string GridTemplateRows { get; set; } = "none";
    public string GridTemplateAreas { get; set; } = "none";
    public string GridAutoFlow { get; set; } = "row";
    public string GridAutoRows { get; set; } = "auto";
    public string GridAutoColumns { get; set; } = "auto";
    public string FontFamily { get; set; } = string.Empty;

    /// <summary>
    /// Raw CSS <c>font-feature-settings</c> value (e.g. <c>"ss05" on, "liga" off</c>),
    /// inherited.  Resolved to enabled OpenType feature tags by
    /// <see cref="GetEnabledFontFeatureTags"/>.
    /// </summary>
    public string? FontFeatureSettings { get; set; }

    /// <summary>
    /// Raw CSS <c>font-variant-alternates</c> value (e.g.
    /// <c>styleset(crossed-doubleu)</c>), inherited.  Resolved against
    /// <c>@font-feature-values</c> into concrete feature tags after the cascade.
    /// </summary>
    public string? FontVariantAlternates { get; set; }

    /// <summary>
    /// Parses <see cref="FontFeatureSettings"/> into a space-separated list of
    /// the OpenType feature tags that are switched on, or <c>null</c> when none.
    /// </summary>
    protected string? GetEnabledFontFeatureTags()
    {
        string? value = FontFeatureSettings;
        if (string.IsNullOrWhiteSpace(value) || value == "normal")
            return null;

        var tags = new System.Text.StringBuilder();
        foreach (var part in value.Split(','))
        {
            var item = part.Trim();
            if (item.Length == 0)
                continue;

            // "<tag>" [ <integer> | on | off ]; a 4-char quoted tag, optionally
            // followed by an on/off/value flag (default = on).
            bool firstQuote = item.Contains('"');
            bool altQuote = item.Contains('\'');
            char quote = firstQuote ? '"' : (altQuote ? '\'' : '\0');
            string tag;
            string flag;
            
            if (quote != '\0')
            {
                int start = item.IndexOf(quote);
                int endq = item.IndexOf(quote, start + 1);

                if (endq <= start)
                    continue;

                tag = item.Substring(start + 1, endq - start - 1).Trim();
                flag = item[(endq + 1)..].Trim();
            }
            else
            {
                var sp = item.Split([' ', '\t'], 2, StringSplitOptions.RemoveEmptyEntries);
                tag = sp[0];
                flag = sp.Length > 1 ? sp[1].Trim() : string.Empty;
            }

            if (tag.Length != 4)
                continue;

            bool enabled = flag.Length == 0
                || flag.Equals("on", StringComparison.OrdinalIgnoreCase)
                || flag == "1"
                || (int.TryParse(flag, out int v) && v != 0);

            if (enabled)
            {
                if (tags.Length > 0)
                    tags.Append(' ');

                tags.Append(tag);
            }
        }

        return tags.Length > 0 ? tags.ToString() : null;
    }

    /// <summary>
    /// Whether a declaration set this box's <c>font-size</c>, as opposed to the box taking its parent's through
    /// <see cref="InheritStyle"/>, which assigns the field and not the property.
    /// </summary>
    private bool FontSizeSpecified { get; set; }

    /// <summary>
    /// The computed font size: an absolute length, or a keyword like <c>medium</c>, which stays one because its size
    /// goes by the font family of each box that inherits it (<see cref="KeywordFontSizePoints"/>).
    /// </summary>
    /// <remarks>
    /// A size that is relative to the parent's, like <c>smaller</c>, <c>80%</c> or <c>calc(1em + 2px)</c>, is resolved
    /// when it is set (CSS Fonts 4 §2.5). Left as written, it would apply once more in each box that inherits it, down to
    /// the one that holds the text.
    /// <para>
    /// It goes by the parent's <see cref="ComputedFontSizePoints"/>, not by its <see cref="ActualFont"/>: that has the
    /// zoom in it, and styles are applied before the page's web fonts are loaded, while a box keeps the font it finds.
    /// </para>
    /// <para>
    /// The viewport is not known by then, either; a <c>vw</c> is 0 until layout. So a size that depends on it, be it by
    /// that of the parent or the root, stays relative until the font is looked up, and what it is relative to is
    /// inherited with it.
    /// </para>
    /// </remarks>
    public string FontSize
    {
        get { return _fontSizeScale == 1 && !IsRelativeFontSize(_fontSize) ? _fontSize : FormatPoints(ComputedFontSizePoints); }
        set
        {
            FontSizeSpecified = true;
            SetFontSize(value?.Trim().ToLowerInvariant() ?? string.Empty);
            InvalidateFontDependentValues();

            if (this is CssBox cssBox)
            {
                foreach (var child in cssBox.Boxes)
                    child.InvalidateFontDependentSubtree();
            }
        }
    }

    /// <summary>
    /// <see cref="FontSize"/> for painting, which resolves some lengths in <c>em</c> by itself and cannot know what a
    /// keyword stands for in the font family of the box. It gets the length instead. Only <c>medium</c> stays, and only
    /// where that is 16px, as it is initially.
    /// </summary>
    internal string FontSizeForPainting
    {
        get
        {
            double? keywordSize = KeywordFontSizePoints(_fontSize);
            bool isInitial = _fontSize == CssConstants.Medium && keywordSize == CssConstants.FontSize;
            return keywordSize is null || isInitial ? FontSize : FormatPoints(ComputedFontSizePoints);
        }
    }

    private void SetFontSize(string value)
    {
        var parent = GetParent();

        // CSS2.1 §6.2.1: 'inherit' resolves to the parent's computed value.
        if (value == CssConstants.Inherit && parent is not null)
        {
            InheritFontSize(parent);
            return;
        }

        // The root element of a document in a frame has no parent. What is relative there goes by the initial size, and
        // not by that of the frame.
        if (parent is CssBox { IsNestedBrowsingContextRoot: true })
            parent = null;

        _fontSizeScale = 1;
        _fontSizeBasis = null;
        _fontSizeRoot = null;

        // In text sized by a keyword, what these come to goes by the font family of each box as well, but not as that
        // keyword does: browsers take 13/16 of it where the family changes to monospace, and 16/13 where it changes back.
        // Those are the sizes of `medium`, so it is kept as a multiple of that.
        if (value is CssConstants.Smaller or CssConstants.Larger
            && (parent is null || parent.KeywordFontSizePoints(parent._fontSize) is not null))
        {
            _fontSize = CssConstants.Medium;
            _fontSizeScale = ScaleFontSize(value, parent is null
                ? 1
                : parent.ComputedFontSizePoints / parent.KeywordFontSizePoints(CssConstants.Medium)!.Value);
            return;
        }

        _fontSize = ReadFontSize(value);

        if (!IsRelativeFontSize(_fontSize))
            return;

        // On the root itself a `rem` goes by the initial size (CSS Values 4 §6.1.1).
        if (MayBeInRootEms(_fontSize) && GetEffectiveRootBoxProperties() is var root && !ReferenceEquals(root, this))
            _fontSizeRoot = root;

        if (IsFontSizeRelativeToViewport
            || parent is { IsFontSizeRelativeToViewport: true }
            || _fontSizeRoot is { IsFontSizeRelativeToViewport: true })
        {
            _fontSizeBasis = parent;
            return;
        }

        _fontSize = FormatPoints(Math.Max(ResolveFontSize(_fontSize, parent, _fontSizeRoot), 0));
        _fontSizeRoot = null;
    }

    private void InheritFontSize(CssBoxProperties box)
    {
        _fontSize = box._fontSize;
        _fontSizeScale = box._fontSizeScale;
        _fontSizeBasis = box._fontSizeBasis;
        _fontSizeRoot = box._fontSizeRoot;
    }

    /// <summary>
    /// The font size in a declared value: a calculation as a whole, but for one that the parser cannot read, and the
    /// first length in anything else.
    /// </summary>
    private static string ReadFontSize(string value)
    {
        if (value.Contains('(') && CssLengthParser.IsValidLength(value))
            return value;

        // CssLength writes one decimal, which is too few for a factor like 1.17em.
        return RegexParserUtils.Search(RegexParserUtils.CssLengthRegex(), value) is not { } length ? value
            : HasFontRelativeUnit(length) ? length
            : new CssLength(length).ToString();
    }

    private static string FormatPoints(double points) => points.ToString("0.0###", CultureInfo.InvariantCulture) + "pt";

    public string FontStyle { get; set; } = "normal";
    public string FontVariant { get; set; } = "normal";
    public string FontWeight { get; set; } = "normal";
    public string ListStyle { get; set; } = string.Empty;

    /// <summary>
    /// The <c>overflow</c> along both axes: one keyword where that is the same, and otherwise <see cref="OverflowX"/> and
    /// <see cref="OverflowY"/> after it. Setting it sets both, as the shorthand does.
    /// </summary>
    public string Overflow
    {
        get
        {
            string x = OverflowX, y = OverflowY;
            return x == y ? x : $"{x} {y}";
        }
        set
        {
            var (x, y) = value?.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries) switch
            {
                [var both] => (both, both),
                [var first, var second] => (first, second),
                _ => (null, null),
            };

            SetOverflow(ReadOverflow(x), ReadOverflow(y));
        }
    }

    /// <summary>
    /// The <c>overflow</c> along the x axis, as browsers compute it. That goes by the other axis, too: a box cannot scroll
    /// along one alone.
    /// </summary>
    /// <remarks>
    /// <c>visible</c> is <c>auto</c> beside an axis that scrolls, if only for a script, as with <c>hidden</c> (CSS Overflow 3
    /// §3.1). <c>clip</c> would be <c>hidden</c> there, but browsers leave it. A table does not scroll: it is <c>hidden</c>
    /// along both axes, or <c>visible</c>.
    /// </remarks>
    internal string OverflowX
    {
        get => ComputeOverflow(_overflowX, _overflowY);
        set => SetOverflow(ReadOverflow(value), _overflowY);
    }

    /// <summary>The <c>overflow</c> along the y axis (see <see cref="OverflowX"/>).</summary>
    internal string OverflowY
    {
        get => ComputeOverflow(_overflowY, _overflowX);
        set => SetOverflow(_overflowX, ReadOverflow(value));
    }

    /// <summary>
    /// Whether <see cref="OverflowY"/> is <c>auto</c> for <c>overflow-x</c> alone: the box has no other <c>overflow-y</c>
    /// than <c>visible</c>.
    /// </summary>
    private protected bool ScrollsDownForItsOverflowX => IsScrolled(_overflowX) && _overflowY == CssConstants.Visible;

    /// <summary>
    /// Whether either axis was given an <c>overflow</c> that scrolls (<see cref="IsScrolled"/>). It is kept, as whether a box
    /// is a scroll container is asked of every box around a float, over and over.
    /// </summary>
    private protected bool HasOverflowThatScrolls { get; private set; }

    private void SetOverflow(string x, string y)
    {
        (_overflowX, _overflowY) = (x, y);
        HasOverflowThatScrolls = IsScrolled(x) || IsScrolled(y);
    }

    private string ComputeOverflow(string axis, string otherAxis)
    {
        if (!HasOverflowThatScrolls)
            return axis;

        if (Display is CssConstants.Table or CssConstants.InlineTable)
            return axis == CssConstants.Hidden && otherAxis == CssConstants.Hidden ? axis : CssConstants.Visible;

        return axis == CssConstants.Visible ? CssConstants.Auto : axis;
    }

    /// <summary>
    /// Whether a box scrolls along an axis with this <c>overflow</c>, if only for a script: whether it is neither
    /// <c>visible</c> nor <c>clip</c>.
    /// </summary>
    internal static bool IsScrolled(string overflow) =>
        overflow is CssConstants.Hidden or CssConstants.Auto or CssConstants.Scroll;

    /// <summary>The keyword that <paramref name="value"/> is, whatever its case, and <c>visible</c> for anything else.</summary>
    private static string ReadOverflow(string? value) => value?.Trim().ToLowerInvariant() switch
    {
        CssConstants.Hidden => CssConstants.Hidden,
        CssConstants.Auto => CssConstants.Auto,
        CssConstants.Scroll => CssConstants.Scroll,
        "clip" => "clip",
        _ => CssConstants.Visible,
    };

    public string ListStylePosition { get; set; } = "outside";
    public string ListStyleImage { get; set; } = string.Empty;
    public string ListStyleType { get; set; } = "disc";

    /// <summary>Semantic role of the element, set during style resolution from tag name.</summary>
    public BoxKind Kind { get; set; } = BoxKind.Anonymous;

    /// <summary>The <c>start</c> attribute of an <c>&lt;ol&gt;</c>, or null if not specified.</summary>
    public int? ListStart { get; set; }

    /// <summary>Whether an <c>&lt;ol&gt;</c> has the <c>reversed</c> attribute.</summary>
    public bool ListReversed { get; set; }

    /// <summary>The number that the <c>value</c> attribute of an <c>&lt;li&gt;</c> gives it, or null if it counts on from the item before.</summary>
    public int? ListValue { get; set; }

    /// <summary>The resolved <c>src</c> attribute for image elements, or null if not applicable.</summary>
    public string? ImageSource { get; set; }

    #endregion CSS Properties

    public PointF Location
    {
        get
        {
            if (_location.IsEmpty && Position == CssConstants.Fixed)
                Location = GetActualLocation(Left, Top);

            return _location;
        }
        set
        {
            _location = value;
            _placedAt = value;
        }
    }

    private PointF _placedAt;

    /// <summary>
    /// Where layout placed this box: its <see cref="Location"/> without the relative offsets that have moved it
    /// since, its own and those of the boxes it is in.
    /// </summary>
    /// <remarks>
    /// <para>
    /// CSS2.1 §9.4.3: a relative offset moves a box, and has no effect on the boxes after it. A box has its
    /// offset as soon as it is laid out, and that of a box it is in as soon as that one is, before the lines and
    /// boxes after it are laid out, so what goes by the room it takes goes by this. The lines, floats and blocks
    /// beside a float went by its <see cref="Location"/>: after a left float of 60 × 20px with <c>top: 5px</c>,
    /// the second line of 20px began beside it, 60px in, where browsers begin it at the left edge.
    /// </para>
    /// <para>
    /// It is kept, and not worked out from the offsets, so that everything around the box is laid out exactly as
    /// it is without them. An offset that is added and taken off again leaves a rounding error, and a line that
    /// starts a millionth of a pixel above the end of a float is beside that float.
    /// </para>
    /// <para>
    /// Setting <see cref="Location"/> places a box. What moves one that may have an offset already has to use
    /// <see cref="MoveAlone"/>, or the box takes its room where the offset has it from then on.
    /// </para>
    /// </remarks>
    internal PointF PlacedAt => _placedAt;

    /// <summary>
    /// Moves this box, and nothing that is in it, and with it the place where it takes its room
    /// (<see cref="PlacedAt"/>), unless it <paramref name="keepsPlace"/>, as it does for a relative offset.
    /// </summary>
    internal virtual void MoveAlone(double dx, double dy, bool keepsPlace = false)
    {
        PointF placedAt = _placedAt;
        Location = new PointF((float)(Location.X + dx), (float)(Location.Y + dy));
        _placedAt = keepsPlace ? placedAt : new PointF((float)(placedAt.X + dx), (float)(placedAt.Y + dy));
    }

    public SizeF Size
    {
        get { return _size; }
        set { _size = value; }
    }

    public RectangleF Bounds => new(Location, Size);

    public double AvailableWidth => Size.Width - ActualBorderLeftWidth - ActualPaddingLeft - ActualPaddingRight - ActualBorderRightWidth;

    public double ActualRight
    {
        get { return Location.X + Size.Width; }
        set { Size = new SizeF((float)(value - Location.X), Size.Height); }
    }

    public double ActualBottom
    {
        get { return Location.Y + Size.Height; }
        set { Size = new SizeF(Size.Width, (float)(value - Location.Y)); }
    }

    /// <summary>The bottom edge of this box where layout placed it (<see cref="PlacedAt"/>).</summary>
    internal double PlacedBottom => PlacedAt.Y + Size.Height;

    /// <summary>The left edge of the room this box takes, that of its margin box where layout placed it (<see cref="PlacedAt"/>).</summary>
    internal double OuterLeft => PlacedAt.X - ActualMarginLeft;

    /// <summary>The top edge of the room this box takes; see <see cref="OuterLeft"/>.</summary>
    internal double OuterTop => PlacedAt.Y - ActualMarginTop;

    /// <summary>The right edge of the room this box takes; see <see cref="OuterLeft"/>.</summary>
    internal double OuterRight => PlacedAt.X + Size.Width + ActualMarginRight;

    /// <summary>The bottom edge of the room this box takes; see <see cref="OuterLeft"/>.</summary>
    internal double OuterBottom => PlacedBottom + ActualMarginBottom;

    public double ClientLeft => Location.X + ActualBorderLeftWidth + ActualPaddingLeft;
    public double ClientTop => Location.Y + ActualBorderTopWidth + ActualPaddingTop;
    public double ClientRight => ActualRight - ActualPaddingRight - ActualBorderRightWidth;
    public double ClientBottom => ActualBottom - ActualPaddingBottom - ActualBorderBottomWidth;
    public RectangleF ClientRectangle => RectangleF.FromLTRB((float)ClientLeft, (float)ClientTop, (float)ClientRight, (float)ClientBottom);

    public double ActualHeight
    {
        get
        {
            if (double.IsNaN(_actualHeight))
            {
                _actualHeight = string.Equals(Height, "inherit", StringComparison.OrdinalIgnoreCase) && GetParent() is { } hParent
                    ? hParent.ActualHeight
                    : ParseLengthWithLineHeight(Height, Size.Height);
            }

            return _actualHeight;
        }
    }

    public double ActualWidth
    {
        get
        {
            if (double.IsNaN(_actualWidth))
            {
                _actualWidth = string.Equals(Width, "inherit", StringComparison.OrdinalIgnoreCase) && GetParent() is { } wParent
                    ? wParent.ActualWidth
                    : ParseLengthWithLineHeight(Width, Size.Width);
            }

            return _actualWidth;
        }
    }

    public double ActualPaddingTop
    {
        get
        {
            if (UsesLogicalFrameInsets())
                return FramePadding('T');

            return ResolvePadding(PaddingTop, ref _actualPaddingTop);
        }
    }

    /// <summary>
    /// The used value of a padding, cached in <paramref name="cache"/> unless it is a percentage.
    /// </summary>
    /// <remarks>
    /// A percentage resolves against a width (CSS2.1 §8.4), and a box is laid out again at a new
    /// width whenever its container settles it later: a column flex container stretches its items
    /// to its own width after laying them out at their shrink-to-fit widths. A percentage cached
    /// on the first read kept the width that read saw, so a <c>padding-top: 50%</c> box, the
    /// intrinsic-ratio pattern of responsive embeds, in an item a 320px column stretches stayed at
    /// the 0px its first, zero-width layout gave it where browsers make it 160. It is resolved on
    /// every read instead, as a percentage margin already is.
    /// </remarks>
    private double ResolvePadding(string padding, ref double cache)
    {
        if (IsPercentageDependent(padding))
            return ResolveMarginOrPadding(padding);

        if (double.IsNaN(cache))
            cache = ParseLengthWithLineHeight(padding, Size.Width);

        return cache;
    }

    private static bool IsPercentageDependent(string? length) =>
        length != null && length.Contains('%');

    /// <summary>Whether any of the box's padding is a percentage.</summary>
    private protected bool HasPercentagePadding =>
        IsPercentageDependent(PaddingLeft) || IsPercentageDependent(PaddingRight)
        || IsPercentageDependent(PaddingTop) || IsPercentageDependent(PaddingBottom);

    /// <summary>
    /// The used value of a margin or padding. A percentage refers to the width of the box's
    /// containing block (CSS2.1 §8.3, §8.4), read from <see cref="TryGetPercentageBasisWidth"/>,
    /// and to the box's own width where that gives none.
    /// </summary>
    /// <remarks>
    /// Every percentage margin and padding resolved against the box's own width, which is the
    /// containing block's only for a box that fills it. A 100px wide box with
    /// <c>padding-top: 50%</c> in a 320px block, the intrinsic-ratio pattern of responsive embeds
    /// given a width, was 50px tall where browsers make it 160, and one with <c>margin-left: 50%</c>
    /// started 50px in where they start it 160px in.
    /// </remarks>
    private double ResolveMarginOrPadding(string length)
    {
        if (IsPercentageDependent(length) && TryGetPercentageBasisWidth(out double basis))
            return ParseLengthWithLineHeight(length, basis);

        return ParseLengthWithLineHeight(length, Size.Width);
    }

    /// <summary>
    /// The width of the containing block a percentage margin or padding of this box refers to, or
    /// false where it refers to the box's own width. Overridden in <see cref="CssBox"/>, which has
    /// the box tree; the property base has no containing block.
    /// </summary>
    protected virtual bool TryGetPercentageBasisWidth(out double width)
    {
        width = 0;
        return false;
    }

    public double ActualPaddingLeft
    {
        get
        {
            if (UsesLogicalFrameInsets())
                return FramePadding('L');

            return ResolvePadding(PaddingLeft, ref _actualPaddingLeft);
        }
    }

    public double ActualPaddingBottom
    {
        get
        {
            if (UsesLogicalFrameInsets())
                return FramePadding('B');

            return ResolvePadding(PaddingBottom, ref _actualPaddingBottom);
        }
    }

    public double ActualPaddingRight
    {
        get
        {
            if (UsesLogicalFrameInsets())
                return FramePadding('R');

            return ResolvePadding(PaddingRight, ref _actualPaddingRight);
        }
    }

    /// <summary>
    /// What a margin takes of the space a <c>stretch</c> size fills: an auto one nothing, though layout has
    /// since rewritten it to the length it came to. Resolved without being kept, where layout has not kept
    /// it yet: the host reads sizes too, while it still gives boxes their margins.
    /// </summary>
    private protected double StretchMarginTop => StretchMargin(MarginTop, IsSpecifiedMarginTopAuto, _actualMarginTop);
    private protected double StretchMarginBottom => StretchMargin(MarginBottom, IsSpecifiedMarginBottomAuto, _actualMarginBottom);
    private protected double StretchMarginLeft => StretchMargin(MarginLeft, IsSpecifiedMarginLeftAuto, _actualMarginLeft);
    private protected double StretchMarginRight => StretchMargin(MarginRight, IsSpecifiedMarginRightAuto, _actualMarginRight);

    private double StretchMargin(string margin, bool isAuto, double kept) =>
        isAuto ? 0 : double.IsNaN(kept) ? ResolveMarginOrPadding(margin) : kept;

    public double ActualMarginTop
    {
        get
        {
            if (double.IsNaN(_actualMarginTop))
            {
                if (MarginTop == CssConstants.Auto)
                {
                    _marginTopWasAuto = true;
                    MarginTop = "0";
                }

                var actualMarginTop = ResolveMarginOrPadding(MarginTop);

                if (IsPercentageDependent(MarginTop))
                    return actualMarginTop;

                _actualMarginTop = actualMarginTop;
            }

            return _actualMarginTop;
        }
    }

    public double CollapsedMarginTop
    {
        get { return double.IsNaN(_collapsedMarginTop) ? 0 : _collapsedMarginTop; }
        set { _collapsedMarginTop = value; }
    }

    public double ActualMarginLeft
    {
        get
        {
            if (RubyColumn is { } column)
                return column.MarginLeft;

            if (_solvedMarginLeft is { } solved && !IsInsideContentMeasurement())
                return solved;

            if (double.IsNaN(_actualMarginLeft))
            {
                if (MarginLeft == CssConstants.Auto)
                {
                    _marginLeftWasAuto = true;
                    MarginLeft = "0";
                }

                var actualMarginLeft = ResolveMarginOrPadding(MarginLeft);

                if (IsPercentageDependent(MarginLeft))
                    return actualMarginLeft;

                _actualMarginLeft = actualMarginLeft;
            }
            return _actualMarginLeft;
        }
    }

    public double ActualMarginBottom
    {
        get
        {
            if (double.IsNaN(_actualMarginBottom))
            {
                if (MarginBottom == CssConstants.Auto)
                {
                    _marginBottomWasAuto = true;
                    MarginBottom = "0";
                }

                var actualMarginBottom = ResolveMarginOrPadding(MarginBottom);

                if (IsPercentageDependent(MarginBottom))
                    return actualMarginBottom;

                _actualMarginBottom = actualMarginBottom;
            }

            return _actualMarginBottom;
        }
    }

    public double ActualMarginRight
    {
        get
        {
            if (RubyColumn is { } column)
                return column.MarginRight;

            if (_solvedMarginRight is { } solved && !IsInsideContentMeasurement())
                return solved;

            if (double.IsNaN(_actualMarginRight))
            {
                if (MarginRight == CssConstants.Auto)
                {
                    _marginRightWasAuto = true;
                    MarginRight = "0";
                }

                var actualMarginRight = ResolveMarginOrPadding(MarginRight);

                if (IsPercentageDependent(MarginRight))
                    return actualMarginRight;

                _actualMarginRight = actualMarginRight;
            }

            return _actualMarginRight;
        }
    }

    public double ActualBorderTopWidth
    {
        get
        {
            if (UsesLogicalFrameInsets())
                return FrameBorderWidth('T');

            if (_collapsedBorders is { } collapsed)
                return collapsed.Top.Width;

            return AuthoredBorderTopWidth;
        }
    }

    /// <summary>The width of this box's own top border, whatever a collapsing table makes of it.</summary>
    internal double AuthoredBorderTopWidth
    {
        get
        {
            if (double.IsNaN(_actualBorderTopWidth))
            {
                _actualBorderTopWidth = SnapAsBorderWidth(ParseBorderWidth(BorderTopWidth));

                if (string.IsNullOrEmpty(_borderTopStyle) || _borderTopStyle == CssConstants.None)
                    _actualBorderTopWidth = 0f;
            }

            return _actualBorderTopWidth;
        }
    }

    public double ActualBorderLeftWidth
    {
        get
        {
            if (UsesLogicalFrameInsets())
                return FrameBorderWidth('L');

            if (_collapsedBorders is { } collapsed)
                return collapsed.Left.Width;

            return AuthoredBorderLeftWidth;
        }
    }

    /// <summary>The width of this box's own left border, whatever a collapsing table makes of it.</summary>
    internal double AuthoredBorderLeftWidth
    {
        get
        {
            if (double.IsNaN(_actualBorderLeftWidth))
            {
                _actualBorderLeftWidth = SnapAsBorderWidth(ParseBorderWidth(BorderLeftWidth));

                if (string.IsNullOrEmpty(_borderLeftStyle) || _borderLeftStyle == CssConstants.None)
                    _actualBorderLeftWidth = 0f;
            }

            return _actualBorderLeftWidth;
        }
    }

    public double ActualBorderBottomWidth
    {
        get
        {
            if (UsesLogicalFrameInsets())
                return FrameBorderWidth('B');

            if (_collapsedBorders is { } collapsed)
                return collapsed.Bottom.Width;

            return AuthoredBorderBottomWidth;
        }
    }

    /// <summary>The width of this box's own bottom border, whatever a collapsing table makes of it.</summary>
    internal double AuthoredBorderBottomWidth
    {
        get
        {
            if (double.IsNaN(_actualBorderBottomWidth))
            {
                _actualBorderBottomWidth = SnapAsBorderWidth(ParseBorderWidth(BorderBottomWidth));

                if (string.IsNullOrEmpty(_borderBottomStyle) || _borderBottomStyle == CssConstants.None)
                    _actualBorderBottomWidth = 0f;
            }

            return _actualBorderBottomWidth;
        }
    }

    public double ActualBorderRightWidth
    {
        get
        {
            if (UsesLogicalFrameInsets())
                return FrameBorderWidth('R');

            if (_collapsedBorders is { } collapsed)
                return collapsed.Right.Width;

            return AuthoredBorderRightWidth;
        }
    }

    /// <summary>The width of this box's own right border, whatever a collapsing table makes of it.</summary>
    internal double AuthoredBorderRightWidth
    {
        get
        {
            if (double.IsNaN(_actualBorderRightWidth))
            {
                _actualBorderRightWidth = SnapAsBorderWidth(ParseBorderWidth(BorderRightWidth));

                if (string.IsNullOrEmpty(_borderRightStyle) || _borderRightStyle == CssConstants.None)
                    _actualBorderRightWidth = 0f;
            }

            return _actualBorderRightWidth;
        }
    }

    public BColor ActualBorderTopColor
    {
        get
        {
            if (_collapsedBorders is { } collapsed && !string.IsNullOrEmpty(collapsed.Top.Color))
                return GetActualColor(collapsed.Top.Color);

            if (_actualBorderTopColor.IsEmpty)
                _actualBorderTopColor = GetActualColor(BorderTopColor);

            return _actualBorderTopColor;
        }
    }

    protected abstract PointF GetActualLocation(string X, string Y);

    protected abstract BColor GetActualColor(string colorStr);

    protected virtual bool TryGetCustomPropertyValue(string propertyName, [NotNullWhen(true)] out string? value)
    {
        value = null;
        return false;
    }

    private string ResolveCssVariables(string? value)
    {
        if (string.IsNullOrEmpty(value) || value.IndexOf("var(", StringComparison.OrdinalIgnoreCase) < 0)
            return value ?? string.Empty;

        string resolved = value;
        for (int i = 0; i < 8 && resolved.Contains("var(", StringComparison.OrdinalIgnoreCase); i++)
        {
            resolved = CssRegex().Replace(resolved, match =>
                {
                    var propertyName = match.Groups[1].Value;
                    if (TryGetCustomPropertyValue(propertyName, out var propertyValue))
                    {
                        if (propertyValue == InvalidCustomPropertySentinel)
                            return match.Groups[2].Success ? match.Groups[2].Value.Trim() : string.Empty;

                        return propertyValue;
                    }

                    return match.Groups[2].Success ? match.Groups[2].Value.Trim() : string.Empty;
                });
        }

        return resolved;
    }

    public BColor ActualBorderLeftColor
    {
        get
        {
            if (_collapsedBorders is { } collapsed && !string.IsNullOrEmpty(collapsed.Left.Color))
                return GetActualColor(collapsed.Left.Color);

            if (_actualBorderLeftColor.IsEmpty)
                _actualBorderLeftColor = GetActualColor(BorderLeftColor);

            return _actualBorderLeftColor;
        }
    }

    public BColor ActualBorderBottomColor
    {
        get
        {
            if (_collapsedBorders is { } collapsed && !string.IsNullOrEmpty(collapsed.Bottom.Color))
                return GetActualColor(collapsed.Bottom.Color);

            if (_actualBorderBottomColor.IsEmpty)
                _actualBorderBottomColor = GetActualColor(BorderBottomColor);

            return _actualBorderBottomColor;
        }
    }

    public BColor ActualBorderRightColor
    {
        get
        {
            if (_collapsedBorders is { } collapsed && !string.IsNullOrEmpty(collapsed.Right.Color))
                return GetActualColor(collapsed.Right.Color);

            if (_actualBorderRightColor.IsEmpty)
                _actualBorderRightColor = GetActualColor(BorderRightColor);

            return _actualBorderRightColor;
        }
    }

    public BColor ActualTextDecorationColor
    {
        get
        {
            if (string.IsNullOrWhiteSpace(TextDecorationColor) ||
                TextDecorationColor.Equals("currentcolor", StringComparison.OrdinalIgnoreCase))
            {
                return ActualColor;
            }

            if (_actualTextDecorationColor.IsEmpty)
                _actualTextDecorationColor = GetActualColor(TextDecorationColor);

            return _actualTextDecorationColor;
        }
    }

    /// <summary>
    /// The physical minimum or maximum size a box uses: its own physical longhand when that has
    /// been given a value, and otherwise whichever flow-relative longhand names the same axis under
    /// the box's writing mode. <paramref name="horizontalTb"/> is the logical property that is
    /// physical in <c>horizontal-tb</c> and <paramref name="vertical"/> the one that takes over in a
    /// vertical mode, so the caller states the mapping once and this only picks between them.
    /// </summary>
    private string ResolvePhysicalBound(
        string physical, string horizontalTb, string vertical, string initial)
    {
        if (!string.IsNullOrEmpty(physical)
            && !physical.Equals(initial, StringComparison.OrdinalIgnoreCase))
        {
            return physical;
        }

        var logical = IsVerticalWritingMode(WritingMode) ? vertical : horizontalTb;
        return string.IsNullOrEmpty(logical) ? physical : logical;
    }

    private string ResolvePhysicalSize(string explicitPhysicalValue, bool isWidth)
    {
        // PROTOTYPE (BROILER_VERTICAL_FLOW): a vertical-writing-mode box that
        // WILL be transposed by the post-layout rotation is laid out in a logical
        // (horizontal) frame whose frame-width is the box's INLINE size and
        // frame-height its BLOCK size; the rotation then swaps them into physical
        // space.  For a vertical writing mode physical 'width' is the block-size
        // and physical 'height' the inline-size, so the frame dimensions come
        // from the *swapped* physical properties (frame-width ← CSS height,
        // frame-height ← CSS width).  Without this an explicitly-sized box lays
        // out un-swapped and the rotation transposes it (a 20×80 inner → 80×20).
        // Gated on WillBeVerticalTransposed so a vertical box that is NOT actually
        // rotated (e.g. an abspos item nested in a vertical container, which the
        // runtime excludes from its container's rotation) is left untouched.
        // The cheap IsVerticalWritingMode check short-circuits the common
        // horizontal-tb case before the parent-chain walk.
        if (HasTurnedSizes)
        {
            string logical = isWidth ? InlineSize : BlockSize;
            if (HasExplicitSize(logical))
                return logical;

            // Also where that is auto: a box with a height alone is as wide as its lines need, not as wide as it is high.
            return isWidth ? _height : _width;
        }

        if (HasExplicitSize(explicitPhysicalValue))
            return explicitPhysicalValue;

        // Legacy path (prototype disabled): vertical-writing-mode boxes swap
        // inline/block onto physical width/height directly (no post-layout
        // rotation).
        bool vertical = IsVerticalWritingMode(WritingMode) && !VerticalFlowPrototype.Enabled;
        var logicalValue = isWidth
            ? (vertical ? BlockSize : InlineSize)
            : (vertical ? InlineSize : BlockSize);

        return HasExplicitSize(logicalValue) ? logicalValue : explicitPhysicalValue;
    }

    /// <summary>
    /// PROTOTYPE (BROILER_VERTICAL_FLOW): whether this box will be transposed by
    /// the post-layout vertical-flow rotation — i.e. it lies inside a vertical
    /// rotation root (a vertical-writing-mode box whose parent is not vertical),
    /// reached without first crossing an out-of-flow box that establishes its own
    /// (non-transposed) rotation context.  Overridden in <see cref="CssBox"/>,
    /// which has the parent chain; the property base has no parent so it cannot
    /// be transposed.
    /// </summary>
    protected virtual bool WillBeVerticalTransposed() => false;

    /// <summary>
    /// Whether the limits of this box's width and height are turned for its layout, as the two are. Overridden in
    /// <see cref="CssBox"/>, as <see cref="WillBeVerticalTransposed"/> is.
    /// </summary>
    internal virtual bool HasTurnedLimits() => false;

    /// <summary>
    /// Whether this box is laid out on its side and turned after, as vertical text is. <see cref="Width"/> is then what its
    /// width is in that layout, which is its height on the page.
    /// </summary>
    internal bool HasTurnedSizes =>
        IsVerticalWritingMode(WritingMode) && VerticalFlowPrototype.Enabled && WillBeVerticalTransposed();

    private static bool HasExplicitSize(string? value) =>
        !string.IsNullOrWhiteSpace(value) &&
        !value.Equals("auto", StringComparison.OrdinalIgnoreCase);

    internal static bool IsVerticalWritingMode(string? writingMode)
    {
        // Nearly every box is horizontal, and the question is asked on every size read.
        if (writingMode is null or "horizontal-tb")
            return false;

        var normalized = writingMode.Trim().ToLowerInvariant();
        return normalized is "vertical-rl" or "vertical-lr" or "sideways-rl" or "sideways-lr";
    }

    /// <summary>
    /// PROTOTYPE (BROILER_VERTICAL_FLOW): a mirrored vertical writing mode
    /// (<c>vertical-rl</c> / <c>sideways-rl</c>) runs its block flow right→left,
    /// so the post-layout rotation (<see cref="CssBox.ApplyVerticalWritingModeFlow"/>)
    /// flips the block axis. Mirrors that transform's own <c>mirror</c> flag.
    /// </summary>
    private protected bool IsMirroredVerticalWritingMode()
    {
        var normalized = WritingMode?.Trim().ToLowerInvariant();
        return normalized is "vertical-rl" or "sideways-rl";
    }

    // PROTOTYPE (BROILER_VERTICAL_FLOW): depth of the logical (horizontal) frame
    // layout currently in progress for a vertical-writing-mode rotation root.
    // Non-zero only between a rotation root entering PerformLayout and its
    // post-layout ApplyVerticalWritingModeFlow, i.e. while its subtree is laid
    // out in the swapped frame — the window in which a transposed box's physical
    // border/padding insets must be read as LOGICAL (frame) insets so they land
    // on the correct axis after rotation. Cleared for the later paint pass, which
    // reads the box's authored PHYSICAL borders (writing-mode never rotates a
    // box's own borders). ThreadStatic so an unrelated document laid out on
    // another thread is unaffected; layout on a given thread is synchronous.
    [ThreadStatic] private static int _verticalFrameLayoutDepth;

    internal static bool InVerticalFrameLayout => _verticalFrameLayoutDepth > 0;
    internal static void PushVerticalFrameLayout() => _verticalFrameLayoutDepth++;
    internal static void PopVerticalFrameLayout() => _verticalFrameLayoutDepth--;

    /// <summary>
    /// A frame layout from <see cref="PushVerticalFrameLayout"/> to <see cref="PopVerticalFrameLayout"/> for a method that
    /// ends it before it returns. With <c>using</c>, it ends where the method fails, too, and only once.
    /// </summary>
    internal sealed class VerticalFrameLayout : IDisposable
    {
        private bool _ended;

        public VerticalFrameLayout() => PushVerticalFrameLayout();

        public void Dispose()
        {
            if (!_ended)
                PopVerticalFrameLayout();

            _ended = true;
        }
    }

    /// <summary>
    /// PROTOTYPE (BROILER_VERTICAL_FLOW): whether this box's physical border and
    /// padding insets must be remapped onto the logical (frame) axes for the
    /// in-progress vertical-flow frame layout. True only for a transposed
    /// vertical-writing-mode box while its rotation root's subtree is being laid
    /// out. The physical→frame edge mapping (see <see cref="FrameBorderWidth"/> /
    /// <see cref="FramePadding"/>) makes a box's authored border-top/bottom
    /// contribute to its <em>inline</em> (post-rotation vertical) extent and its
    /// border-left/right to its <em>block</em> (post-rotation horizontal) extent,
    /// rather than the frame reading them un-rotated (which inflated the block
    /// extent by the inline-axis borders — a table-caption's blue box rendered
    /// ~2.3× too wide).
    /// </summary>
    private bool UsesLogicalFrameInsets() =>
        InVerticalFrameLayout
        && IsVerticalWritingMode(WritingMode)
        && WillBeVerticalTransposed();

    private double RawActualBorderWidth(string widthValue, string styleValue)
    {
        if (string.IsNullOrEmpty(styleValue) || styleValue == CssConstants.None)
            return 0f;
        return SnapAsBorderWidth(ParseBorderWidth(widthValue));
    }

    /// <summary>
    /// Resolves the width of a border or an outline, a length or a keyword, and applies native <c>zoom</c> the
    /// same way <see cref="ParseUsedLength"/> does.
    /// </summary>
    private double ParseBorderWidth(string width)
    {
        // Before the zoom scope, as in ParseUsedLength.
        double emHeight = GetEmHeight();
        double? rootEmHeight = RootEmHeightFor(width);

        if (NeedsCalcZoomScope(width))
        {
            CssLengthParser.SetElementZoom(EffectiveZoom, 1.0);
            try { return ApplyZoomToLength(width, CssLengthParser.GetActualBorderWidth(width, emHeight, rootEmHeight)); }
            finally { CssLengthParser.SetElementZoom(1.0, 1.0); }
        }

        return ApplyZoomToLength(width, CssLengthParser.GetActualBorderWidth(width, emHeight, rootEmHeight));
    }

    /// <summary>
    /// CSS Values 4 §6.1.1, "snap as a border width": a border width between 0 and 1px is 1px,
    /// and one wider than 1px is rounded down to whole pixels, a CSS pixel being a device pixel
    /// here.
    /// </summary>
    /// <remarks>
    /// Borders were as wide as given: a <c>0.5px</c> border made a 100px box 101px wide, where
    /// browsers make it 102px with a 1px border, and a <c>2.7px</c> one made it 105.4px, where
    /// browsers make it 104px.
    /// </remarks>
    internal static double SnapAsBorderWidth(double width)
    {
        if (width <= 0 || double.IsNaN(width) || double.IsInfinity(width))
            return width;

        return width < 1 ? 1 : Math.Floor(width + 1e-6);
    }

    // Frame edges are the logical (horizontal-tb LTR) frame's physical edges;
    // each maps to the authored physical side that must land there so the
    // post-layout rotation places it on the correct physical edge. Block-axis
    // edges (frame top/bottom) flip for a mirrored (rl) writing mode; inline-axis
    // edges (frame left/right, from the box's physical top/bottom) do not.
    private double FrameBorderWidth(char frameEdge)
    {
        bool mirror = IsMirroredVerticalWritingMode();
        return frameEdge switch
        {
            'T' => mirror ? RawActualBorderWidth(BorderRightWidth, BorderRightStyle)
                          : RawActualBorderWidth(BorderLeftWidth, BorderLeftStyle),
            'B' => mirror ? RawActualBorderWidth(BorderLeftWidth, BorderLeftStyle)
                          : RawActualBorderWidth(BorderRightWidth, BorderRightStyle),
            'L' => RawActualBorderWidth(BorderTopWidth, BorderTopStyle),
            'R' => RawActualBorderWidth(BorderBottomWidth, BorderBottomStyle),
            _ => 0f,
        };
    }

    private double FramePadding(char frameEdge)
    {
        bool mirror = IsMirroredVerticalWritingMode();
        return frameEdge switch
        {
            'T' => ParseLengthWithLineHeight(mirror ? PaddingRight : PaddingLeft, Size.Width),
            'B' => ParseLengthWithLineHeight(mirror ? PaddingLeft : PaddingRight, Size.Width),
            'L' => ParseLengthWithLineHeight(PaddingTop, Size.Width),
            'R' => ParseLengthWithLineHeight(PaddingBottom, Size.Width),
            _ => 0f,
        };
    }

    /// <summary>The horizontal component of a corner radius: the first of its one or two values.</summary>
    internal static string? FirstCornerRadiusComponent(string? radius) =>
        string.IsNullOrWhiteSpace(radius) ? radius : CssUtils.SplitOutsideFunctions(radius)[0];

    private double ParseCornerRadius(string? radius)
    {
        // Nearly every corner of a page has the initial value.
        if (string.IsNullOrWhiteSpace(radius) || radius == "0") return 0;
        // A corner radius may carry two values — `border-top-left-radius: 75px 50px` is an ellipse,
        // horizontal radius then vertical. Only the horizontal one is resolved here; the vertical is
        // derived at paint time, where the box height is known. Handing the whole pair to the
        // single-length parser made it fail and return 0, so a two-value corner did not round at all.
        radius = FirstCornerRadiusComponent(radius);
        if (string.IsNullOrWhiteSpace(radius))
            return 0;

        double basis = radius.Contains('%', StringComparison.Ordinal)
            ? Math.Max(0, Size.Width)
            : 0;

        // Paint-only used length (increment 5): border-radius scales with the box's zoom — absolute
        // radii × EffectiveZoom, a `%` radius resolves against the box's own (already zoom-scaled) border
        // box so it carries the full factor already. Where the paint walker derives the Y radius
        // proportionally from this X value, that scales with no further work.
        // A calculation that comes out below 0 counts as 0 (CSS Values 4 §10.12).
        return Math.Max(0, ParseUsedLength(radius, basis));
    }

    public double ActualCornerNw
    {
        get
        {
            if (CornerNwRadius != null && CornerNwRadius.Contains('%', StringComparison.Ordinal))
                return ParseCornerRadius(CornerNwRadius);

            if (double.IsNaN(_actualCornerNw))
                _actualCornerNw = ParseCornerRadius(CornerNwRadius);

            return _actualCornerNw;
        }
    }

    public double ActualCornerNe
    {
        get
        {
            if (CornerNeRadius != null && CornerNeRadius.Contains('%', StringComparison.Ordinal))
                return ParseCornerRadius(CornerNeRadius);

            if (double.IsNaN(_actualCornerNe))
                _actualCornerNe = ParseCornerRadius(CornerNeRadius);

            return _actualCornerNe;
        }
    }

    public double ActualCornerSe
    {
        get
        {
            if (CornerSeRadius != null && CornerSeRadius.Contains('%', StringComparison.Ordinal))
                return ParseCornerRadius(CornerSeRadius);

            if (double.IsNaN(_actualCornerSe))
                _actualCornerSe = ParseCornerRadius(CornerSeRadius);

            return _actualCornerSe;
        }
    }

    public double ActualCornerSw
    {
        get
        {
            if (CornerSwRadius != null && CornerSwRadius.Contains('%', StringComparison.Ordinal))
                return ParseCornerRadius(CornerSwRadius);

            if (double.IsNaN(_actualCornerSw))
                _actualCornerSw = ParseCornerRadius(CornerSwRadius);

            return _actualCornerSw;
        }
    }

    public bool IsRounded => ActualCornerNe > 0f || ActualCornerNw > 0f || ActualCornerSe > 0f || ActualCornerSw > 0f;

    /// <summary>
    /// Whether geometry anti-aliasing should be avoided. Returns false by
    /// default; subclasses may override to provide container-specific behavior.
    /// </summary>
    public virtual bool AvoidGeometryAntialias => false;

    public double ActualWordSpacing { get; private set; } = double.NaN;

    /// <summary>The space that <c>letter-spacing</c> puts after each letter, once the text is measured.</summary>
    internal double ActualLetterSpacing { get; private set; }

    public BColor ActualColor
    {
        get
        {
            if (_actualColor.IsEmpty)
                _actualColor = GetActualColor(Color);

            return _actualColor;
        }
    }

    public BColor ActualBackgroundColor
    {
        get
        {
            if (_actualBackgroundColor.IsEmpty)
                _actualBackgroundColor = GetActualColor(BackgroundColor);

            return _actualBackgroundColor;
        }
    }

    public BColor ActualBackgroundGradient
    {
        get
        {
            if (_actualBackgroundGradient.IsEmpty)
            {
                // "none" is the initial value and means no gradient; resolve to
                // fully-transparent so callers can simply check A > 0.  Without
                // this guard, GetActualColor("none") falls back to Color.Black
                // (opaque), which would cause EmitBackground to paint unintended
                // black fills.
                if (string.IsNullOrEmpty(BackgroundGradient) ||
                    string.Equals(BackgroundGradient, "none", StringComparison.OrdinalIgnoreCase))
                    _actualBackgroundGradient = BColor.FromArgb(0, 0, 0, 0);
                else
                    _actualBackgroundGradient = GetActualColor(BackgroundGradient);
            }

            return _actualBackgroundGradient;
        }
    }

    public double ActualBackgroundGradientAngle
    {
        get
        {
            if (double.IsNaN(_actualBackgroundGradientAngle))
                _actualBackgroundGradientAngle = CssLengthParser.ParseNumber(BackgroundGradientAngle, 360f);

            return _actualBackgroundGradientAngle;
        }
    }

    public ILayoutFont ActualFont
    {
        get
        {
            if (_actualFont != null)
                return _actualFont;

            if (string.IsNullOrEmpty(FontFamily))
                FontFamily = CssConstants.DefaultFont;

            if (string.IsNullOrEmpty(_fontSize))
                FontSize = CssConstants.FontSize.ToString(CultureInfo.InvariantCulture) + "pt";

            LayoutFontStyle st = LayoutFontStyle.Regular;

            if (FontStyle == CssConstants.Italic || FontStyle == CssConstants.Oblique)
                st |= LayoutFontStyle.Italic;

            if (IsBoldWeight(FontWeight, GetParent()))
                st |= LayoutFontStyle.Bold;

            double size = ComputedFontSizePoints;

            // The font is kept from here on, so the size can be, too. The boxes inside then find it here and
            // need not go further up.
            if (_fontSizeBasis is not null)
            {
                _fontSize = FormatPoints(size);
                _fontSizeBasis = null;
                _fontSizeRoot = null;
            }

            // Native CSS `zoom`: the used font size is the computed (unzoomed) size scaled by the
            // effective zoom, so that of the ancestors is applied exactly once.
            _actualFont = GetCachedFont(FontFamily, size * EffectiveZoom, st, GetEnabledFontFeatureTags());

            return _actualFont;
        }
    }

    protected abstract ILayoutFont GetCachedFont(string fontFamily, double fsize, LayoutFontStyle st, string? fontFeatures);

    public double ActualLineHeight
    {
        get
        {
            if (double.IsNaN(_actualLineHeight))
            {
                // CSS2.1 §10.8: "normal" line-height uses a UA-chosen value.
                // Prefer the font's own line metrics so layout matches browser
                // line boxes more closely than a fixed 1.2× fallback.
                if (LineHeight == "normal" || string.IsNullOrEmpty(LineHeight))
                    _actualLineHeight = GetNormalLineHeight();
                else
                    _actualLineHeight = ParseLineHeightLength(LineHeight, GetEmHeight());
            }

            return _actualLineHeight;
        }
    }

    public double ActualTextIndent
    {
        get
        {
            if (double.IsNaN(_actualTextIndent))
                _actualTextIndent = ParseLengthWithLineHeight(TextIndent, Size.Width);

            return _actualTextIndent;
        }
    }

    /// <summary>
    /// The <c>text-indent</c> of this box as it counts in a width that goes by the content. A percentage in it is one of the
    /// width that is being measured, and counts for nothing (CSS Text 3 §8.1).
    /// </summary>
    /// <remarks>
    /// Not <see cref="ActualTextIndent"/>, which keeps what a percentage first comes to: the box does not have its width yet
    /// when it is measured, and would be laid out with a percentage of none.
    /// </remarks>
    internal double ContributedTextIndent =>
        IsPercentageDependent(TextIndent) ? ParseLengthWithLineHeight(TextIndent, 0) : ActualTextIndent;

    public double ActualBorderSpacingHorizontal
    {
        get
        {
            if (double.IsNaN(_actualBorderSpacingHorizontal))
                _actualBorderSpacingHorizontal = ParseBorderSpacing(vertical: false);

            return _actualBorderSpacingHorizontal;
        }
    }

    public double ActualBorderSpacingVertical
    {
        get
        {
            if (double.IsNaN(_actualBorderSpacingVertical))
                _actualBorderSpacingVertical = ParseBorderSpacing(vertical: true);

            return _actualBorderSpacingVertical;
        }
    }

    /// <summary>One of the two lengths of <see cref="BorderSpacing"/>, or the one that it has for both.</summary>
    /// <remarks>
    /// They were found by their units, which passed over a <c>0</c> without one, and over <c>rem</c> and <c>vw</c>:
    /// with <c>0 10px</c>, the cells were 10px apart both ways.
    /// </remarks>
    private double ParseBorderSpacing(bool vertical)
    {
        var lengths = CssUtils.SplitOutsideFunctions(BorderSpacing);

        if (lengths.Count == 0)
            return 0;

        // A calculation that comes out below 0 counts as 0 (CSS Values 4 §10.12).
        return Math.Max(0, ParseLengthWithLineHeight(vertical && lengths.Count > 1 ? lengths[1] : lengths[0], 0));
    }

    protected abstract CssBoxProperties? GetParent();

    public double GetEmHeight() => ActualFont.Size * CssMetrics.PtToPx;

    /// <summary>
    /// A length of this box in CSS pixels, before its <c>zoom</c>: <c>em</c> goes by the font size of the box,
    /// and <c>rem</c> by that of the root.
    /// </summary>
    /// <remarks>
    /// Every length of a box is resolved here, or in one of the methods below that add line heights and zoom.
    /// Most were resolved by a call of <see cref="CssLengthParser"/> with the font size of the box alone, and
    /// the parser takes 16px for a <c>rem</c> then: with <c>html { font-size: 62.5% }</c>, an inset of
    /// <c>10rem</c> or a <c>width: calc(10rem + 4px)</c> was 60px too much.
    /// </remarks>
    internal double ParseLength(string? length, double hundredPercent, bool fontAdjust = false) =>
        string.IsNullOrEmpty(length)
            ? 0
            : CssLengthParser.ParseLength(length, hundredPercent, GetEmHeight(), defaultUnit: null, fontAdjust,
                returnPoints: false, rootEmFactor: RootEmHeightFor(length));

    /// <summary>
    /// The font size of the root for a length that may be in <c>rem</c>, and null for any other: it takes a walk
    /// to the root to look it up.
    /// </summary>
    private double? RootEmHeightFor(string? length) => MayBeInRootEms(length) ? GetRootEmHeight() : null;

    private static bool MayBeInRootEms([NotNullWhen(true)] string? length) =>
        length is not null && length.Contains(CssConstants.Rem, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// The width of the "0" (ZERO, U+0030) glyph in this box's font — the CSS
    /// definition of the <c>ch</c> unit (CSS Values 3 §5.1.1). Returns
    /// <see cref="double.NaN"/> when no measuring environment is available yet,
    /// so callers fall back to the font-relative approximation. Overridden by
    /// <see cref="CssBox"/> to measure against the real font.
    /// </summary>
    protected virtual double GetChWidth() => double.NaN;

    /// <summary>
    /// Native CSS <c>zoom</c>: scales a resolved absolute length by <see cref="EffectiveZoom"/> (CSS
    /// Viewport — <c>zoom</c> multiplies used values). Applied per unit: absolute lengths
    /// (<c>px</c>/<c>pt</c>/<c>cm</c>/<c>mm</c>/<c>in</c>/<c>pc</c>/<c>q</c>), root-relative <c>rem</c>/
    /// <c>rlh</c>, keyword widths and unitless values scale by the full effective zoom; font-relative
    /// units (<c>em</c>/<c>ex</c>/<c>ch</c>/<c>ic</c>/non-root <c>lh</c>) are already scaled through the
    /// zoomed font metrics (<see cref="ActualFont"/>) and are left unchanged; viewport units are
    /// unaffected. A percentage has no zoom of its own, whichever size it is one of, and the terms of a
    /// <c>calc()</c> each have theirs from the parser (<see cref="NeedsCalcZoomScope"/>). No-op unless
    /// <see cref="NativeZoom"/> is enabled and this box is zoomed, so it is inert by default.
    /// </summary>
    /// <remarks>
    /// Browsers take a percentage of the size that it refers to as that is on the page. The containing block has the
    /// <c>zoom</c> of all that is around the box in its size, and the box's own does not count: in 200px, one with
    /// <c>zoom: 2; width: 50%</c> is 100px wide. It was multiplied by the box's own zoom, which made that 200px.
    /// </remarks>
    internal double ApplyZoomToLength(string length, double resolved)
    {
        if (!NativeZoom.Enabled)
            return resolved;

        var t = length?.Trim();
        if (string.IsNullOrEmpty(t) || t == "0" || t.Equals("auto", StringComparison.OrdinalIgnoreCase))
            return resolved;
        if (t.Contains('('))
            return resolved; // calc()/math — handled by CssLengthParser (increment 3 calc patch)

        var lower = t.ToLowerInvariant();
        if (lower.EndsWith('%'))
            return resolved; // one of a size that has its zoom in it already
        if (HasFontRelativeUnit(lower))
            return resolved; // font-relative — already scaled via the zoomed font metrics
        if (lower.EndsWith("vw") || lower.EndsWith("vh") || lower.EndsWith("vmin") || lower.EndsWith("vmax"))
            return resolved; // viewport-relative — unaffected by element zoom

        return resolved * EffectiveZoom; // absolute / rem / keyword / unitless
    }

    /// <summary>Whether a length, in lower case, is in a unit that goes by the font of the element, not of the root.</summary>
    private static bool HasFontRelativeUnit(string length) =>
        (length.EndsWith("em", StringComparison.Ordinal) && !length.EndsWith("rem", StringComparison.Ordinal))
        || length.EndsWith("ex", StringComparison.Ordinal)
        || length.EndsWith("ch", StringComparison.Ordinal)
        || length.EndsWith("ic", StringComparison.Ordinal)
        || (length.EndsWith("lh", StringComparison.Ordinal) && !length.EndsWith("rlh", StringComparison.Ordinal));

    /// <summary>
    /// Resolves a used length (an inset, or an abspos/percentage block size / min-/max-size) against its
    /// basis via <see cref="ParseLength(string,double,bool)"/> —
    /// i.e. without the line-height context of <see cref="ParseLengthWithLineHeight(string,double)"/> —
    /// and applies native <c>zoom</c> the same way <see cref="ApplyZoomToLength"/> does: absolute lengths
    /// scale by <see cref="EffectiveZoom"/>, <c>em</c>/<c>ch</c> ride the already-zoomed font, and viewport units
    /// and percentages are untouched. Inert unless <see cref="NativeZoom"/> is enabled and the box is zoomed —
    /// flag-off it is byte-identical to a bare <c>ParseLength</c>.
    /// </summary>
    /// <param name="basis">The size a percentage is one of, as it is on the page: with its zoom.</param>
    private protected double ParseUsedLength(string? value, double basis)
    {
        if (string.IsNullOrWhiteSpace(value))
            return 0;

        if (NeedsCalcZoomScope(value))
        {
            // Before the zoom scope: where this is the first length to need the font, that parses the font
            // size, and inside the scope it would be zoomed there and once more by ActualFont. That of the
            // root is parsed for each length in rem.
            double emHeight = GetEmHeight();
            double? rootEmHeight = RootEmHeightFor(value);

            CssLengthParser.SetElementZoom(EffectiveZoom, 1.0);
            try
            {
                return ApplyZoomToLength(value, CssLengthParser.ParseLength(
                    value, basis, emHeight, null, false, false, rootEmFactor: rootEmHeight));
            }
            finally { CssLengthParser.SetElementZoom(1.0, 1.0); }
        }
        return ApplyZoomToLength(value, ParseLength(value, basis));
    }

    /// <summary>
    /// Resolves a <c>width</c>, <c>min-width</c> or <c>max-width</c> of this box where the table layout sizes it, a
    /// line holds it, a box around it is measured by its content, or it is a replaced box or an <c>&lt;hr&gt;</c>.
    /// </summary>
    /// <remarks>
    /// The <c>zoom</c> of this box scales its lengths, as in <see cref="ParseUsedLength"/>. These widths went without the
    /// zoom: in a table with <c>zoom: 2</c>, a cell with <c>width: 20px</c> was 20px wide, where browsers make it 40px wide.
    /// </remarks>
    internal double ParseUsedWidth(string? width, double basis) => ParseUsedLength(width, basis);

    /// <summary>
    /// Resolves a <c>height</c>, <c>min-height</c> or <c>max-height</c> of this box, zoomed as
    /// <see cref="ParseUsedWidth"/> zooms a width.
    /// </summary>
    internal double ParseUsedHeight(string? height, double basis) => ParseUsedLength(height, basis);

    /// <summary>
    /// True when a length must be parsed under the CSS length parser's element-<c>zoom</c> scope
    /// (<see cref="Broiler.CSS.CssLengthParser.SetElementZoom"/>): a <c>calc()</c>/<c>min()</c>/<c>max()</c>
    /// mixes units that the post-hoc <see cref="ApplyZoomToLength"/> cannot scale (absolute vs <c>%</c> vs
    /// font-/viewport-relative), so the per-unit factors are set on the parser for the parse instead
    /// (increment-3 calc wiring, the parent side of the <c>Broiler.CSS</c> calc patch). No-op unless native
    /// <c>zoom</c> is on, the box is zoomed, and the length actually contains a <c>(</c> — so flag-off it is
    /// byte-identical.
    /// </summary>
    private bool NeedsCalcZoomScope(string? length)
        => NativeZoom.Enabled
           && !string.IsNullOrEmpty(length)
           && length.Contains('(')
           && EffectiveZoom != 1.0;

    /// <param name="hundredPercent">The size a percentage is one of, as it is on the page: with its zoom.</param>
    protected double ParseLengthWithLineHeight(string length, double hundredPercent)
    {
        // CSS Values 3 §5.1.1: 1ch is the advance measure of the "0" glyph in the
        // element's font. Resolve it from the real font metrics when a measuring
        // environment is available (e.g. Ahem's "0" is a full 1em, not the 0.5em
        // approximation the generic length parser uses). Fall back to the parser
        // for calc()/unavailable-metrics cases.
        if (!string.IsNullOrWhiteSpace(length)
            && length.EndsWith("ch", StringComparison.OrdinalIgnoreCase)
            && !length.EndsWith("rch", StringComparison.OrdinalIgnoreCase)
            && double.TryParse(length[..^2], NumberStyles.Float, CultureInfo.InvariantCulture, out var chCount))
        {
            double chWidth = GetChWidth();
            if (!double.IsNaN(chWidth) && chWidth > 0)
                return ApplyZoomToLength(length, chCount * chWidth);
        }

        if (NeedsCalcZoomScope(length))
        {
            // Before the zoom scope: where this is the first length to need them, these parse the font size
            // and the line heights, of this box and of those above it. Inside the scope they would be zoomed
            // there and once more by the box they belong to, and stay cached like that.
            double emHeight = GetEmHeight();
            double lineHeight = ActualLineHeight;
            double rootLineHeight = GetRootLineHeight();
            double? rootEmHeight = RootEmHeightFor(length);

            CssLengthParser.SetElementZoom(EffectiveZoom, 1.0);
            try
            {
                return ApplyZoomToLength(length, CssLengthParser.ParseLength(
                    length, hundredPercent, emHeight, null, false, false,
                    lineHeight, rootLineHeight, rootEmHeight));
            }
            finally { CssLengthParser.SetElementZoom(1.0, 1.0); }
        }

        // The root's line height is a walk to the root, and nearly no length needs it.
        bool usesLineHeight = MayBeInLineHeights(length);

        return ApplyZoomToLength(length, CssLengthParser.ParseLength(
            length,
            hundredPercent,
            GetEmHeight(),
            null,
            false,
            false,
            usesLineHeight ? ActualLineHeight : null,
            usesLineHeight ? GetRootLineHeight() : null,
            RootEmHeightFor(length)));
    }

    /// <summary>Whether a length may be in <c>lh</c> or <c>rlh</c>: ends in one, or is a function that may hold one.</summary>
    private static bool MayBeInLineHeights(string? length) =>
        length is not null
        && (length.Contains('(') || length.AsSpan().TrimEnd().EndsWith("lh", StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// The used value of a <c>line-height</c> other than <c>normal</c>. The parser zooms the terms in absolute
    /// units, <c>rem</c> and <c>rlh</c> by <see cref="EffectiveZoom"/>, alone and in a calculation. A number, a
    /// percentage and the terms in <c>em</c>, <c>ex</c>, <c>ch</c> and <c>ic</c> go by the font, which has that
    /// zoom already. Those in viewport units have none, as in other lengths.
    /// </summary>
    private double ParseLineHeightLength(string length, double hundredPercent)
    {
        // Before the zoom scope, as in ParseLengthWithLineHeight.
        double zoom = EffectiveZoom;
        double emHeight = GetEmHeight();
        double rootLineHeight = GetRootLineHeight();
        double? rootEmHeight = RootEmHeightFor(length);

        // In a line height, lh goes by the line height of the parent, which has the parent's zoom only.
        double parentLineHeight = GetParent() is { } parent
            ? parent.ActualLineHeight / parent.EffectiveZoom * zoom
            : GetNormalLineHeight();

        CssLengthParser.SetElementZoom(zoom, 1.0);
        try
        {
            return CssLengthParser.ParseLength(
                length, hundredPercent, emHeight, null, false, false,
                parentLineHeight, rootLineHeight, rootEmHeight);
        }
        finally { CssLengthParser.SetElementZoom(1.0, 1.0); }
    }

    /// <summary>
    /// The line height of the root element, which lengths in <c>rlh</c> go by, without the root's zoom: such a
    /// length is zoomed like an absolute one, and the <see cref="EffectiveZoom"/> of its box has the root's in it.
    /// </summary>
    private double GetRootLineHeight()
    {
        var root = GetEffectiveRootBoxProperties();
        double zoom = root.EffectiveZoom;

        if (!ReferenceEquals(root, this))
            return root.ActualLineHeight / zoom;

        if (!double.IsNaN(_actualLineHeight))
            return _actualLineHeight / zoom;

        double normalLineHeight = GetNormalLineHeight() / zoom;

        if (LineHeight == "normal" || string.IsNullOrEmpty(LineHeight))
            return normalLineHeight;

        double emHeight = GetEmHeight() / zoom;

        return CssLengthParser.ParseLength(
            LineHeight,
            emHeight,
            emHeight,
            null,
            false,
            false,
            normalLineHeight,
            normalLineHeight,
            RootEmHeightFor(LineHeight));
    }

    private double GetNormalLineHeight()
    {
        // ActualFont.Height is already expressed in CSS pixels (the font
        // compat factory bakes the pt→px ratio into the returned metric), so
        // it must NOT be scaled by 96/72 again here — doing so inflated the
        // 'normal' line height by ~1.33x (e.g. Arial 32px produced a 50px
        // line box instead of the ~37px browsers use).
        // Rounded UP, which is measurably not what the reference engine does at most sizes — and
        // is nonetheless kept. Flooring instead matches Chromium on 12 of 19 font sizes swept from
        // 8px to 48px where this matches 6 (it would fix 16px to 18, 24px to 27, 32px to 37), but
        // measured over the WPT suite it *lost*: css-values `lh` unit and
        // css-overflow clip-border-box-with-size regressed while css-align
        // safe-justify-self-vrl recovered, a net −1. Whole-page rendering is the authority here,
        // not a single metric compared in isolation. Closing the gap properly needs real per-size
        // ascent/descent from the font backend rather than a rounding mode over this one number.
        double fontHeight = ActualFont.Height;
        return fontHeight > 0 ? Math.Ceiling(fontHeight) : GetEmHeight() * CssMetrics.NormalLineHeightFactor;
    }

    /// <summary>
    /// The font size of the root element in CSS pixels, which <c>rem</c> goes by (CSS Values 4 §6.1.1), without
    /// the <c>zoom</c> of the root: a length in <c>rem</c> gets that of the box it is for, like one in pixels.
    /// </summary>
    internal double GetRootEmHeight() => GetEffectiveRootBoxProperties().GetEmHeightAsRoot();

    /// <summary><see cref="GetRootEmHeight"/> for the boxes in this one, which is the root element of their document.</summary>
    private double GetEmHeightAsRoot()
    {
        // The boxes of a document in a frame inherit the font size of the frame. The document itself does not,
        // and its root has the initial size if it declares none. Without a root element, the box of the frame is it.
        bool isInFrame = this is CssBox { IsNestedBrowsingContextRoot: true }
            || GetViewportBox() is CssBox { IsNestedBrowsingContextRoot: true };

        if (isInFrame && !FontSizeSpecified)
            return CssMetrics.DefaultFontSizePx;

        return ComputedFontSizePoints * CssMetrics.PtToPx;
    }

    /// <summary>
    /// The box of the root element of the document that this box is in, which in a frame is a document of its own.
    /// </summary>
    private CssBoxProperties GetEffectiveRootBoxProperties() => GetRootBox(GetViewportBox());

    /// <summary>
    /// The box that holds the document this box is in: the top of the tree or, in a frame, the
    /// <see cref="CssBox.IsNestedBrowsingContextRoot"/> above it. That box itself is part of the page around it,
    /// from which it inherits.
    /// </summary>
    private CssBoxProperties GetViewportBox()
    {
        var box = this;
        while ((box.GetParent() ?? (box as CssBox)?.MarkerOf) is { } next)
        {
            box = next;
            if (box is CssBox { IsNestedBrowsingContextRoot: true })
                break;
        }

        return box;
    }

    private static CssBoxProperties GetRootBox(CssBoxProperties viewport)
    {
        if (viewport is not CssBox root)
            return viewport;

        while ((root.HtmlTag == null || root.IsNestedBrowsingContextRoot) && root.Boxes.Count == 1)
        {
            var child = root.Boxes[0];
            if (ReferenceEquals(child, root))
                break;

            root = child;
        }

        return root;
    }

    /// <summary>
    /// Resolves a CSS font-weight value to a numeric weight (100–900)
    /// per CSS 2.1 §15.6. Handles keywords <c>normal</c>, <c>bold</c>,
    /// <c>bolder</c>, <c>lighter</c>, and numeric strings.
    /// </summary>
    internal static int ResolveNumericFontWeight(string fontWeight, CssBoxProperties? parent)
    {
        if (string.IsNullOrEmpty(fontWeight) || fontWeight == CssConstants.Normal || fontWeight == CssConstants.Inherit)
            return 400;

        if (fontWeight == CssConstants.Bold)
            return 700;

        if (int.TryParse(fontWeight, out int numeric))
            return Math.Clamp(numeric, 100, 900);

        if (fontWeight == CssConstants.Bolder || fontWeight == CssConstants.Lighter)
        {
            int parentWeight = 400;
            if (parent != null)
                parentWeight = ResolveNumericFontWeight(parent.FontWeight, parent.GetParent());

            return fontWeight == CssConstants.Bolder
                ? ResolveBolder(parentWeight)
                : ResolveLighter(parentWeight);
        }

        // Any other non-empty, non-normal value is treated as bold
        return 700;
    }

    /// <summary>
    /// CSS 2.1 §15.6: <c>bolder</c> selects the next weight above the inherited value.
    /// </summary>
    private static int ResolveBolder(int parentWeight)
    {
        if (parentWeight < 400) return 400;
        if (parentWeight < 600) return 700;

        return 900;
    }

    /// <summary>
    /// CSS 2.1 §15.6: <c>lighter</c> selects the next weight below the inherited value.
    /// </summary>
    private static int ResolveLighter(int parentWeight)
    {
        if (parentWeight > 700) return 400;
        if (parentWeight > 500) return 400;

        return 100;
    }

    /// <summary>
    /// Returns <c>true</c> when the resolved numeric font weight is 600 or above,
    /// meaning the font should use a bold face.
    /// </summary>
    private static bool IsBoldWeight(string fontWeight, CssBoxProperties? parent)
    {
        if (string.IsNullOrEmpty(fontWeight) || fontWeight == CssConstants.Normal || fontWeight == CssConstants.Inherit)
            return false;

        return ResolveNumericFontWeight(fontWeight, parent) >= 600;
    }

    protected void SetAllBorders(string? style = null, string? width = null, string? color = null)
    {
        if (style != null)
            BorderLeftStyle = BorderTopStyle = BorderRightStyle = BorderBottomStyle = style;

        if (width != null)
            BorderLeftWidth = BorderTopWidth = BorderRightWidth = BorderBottomWidth = width;

        if (color != null)
            BorderLeftColor = BorderTopColor = BorderRightColor = BorderBottomColor = color;
    }

    protected internal void MeasureWordSpacing(ILayoutEnvironment g)
    {
        if (!double.IsNaN(ActualWordSpacing))
            return;

        ActualLetterSpacing = UsedSpacing(LetterSpacing, _letterSpacingDeclarer);
        ActualWordSpacing = CssUtils.WhiteSpace(g, this) + ActualLetterSpacing;
    }

    /// <summary>
    /// What <c>word-spacing</c> adds to each space in the text of this box, with the box's zoom.
    /// </summary>
    /// <remarks>
    /// A percentage is one of the font size of this box, but an <c>em</c> is that of the box that declares it (CSS Text 4
    /// §8.1): below <c>word-spacing: 1em</c> in 16px text, the words of a 32px heading are 16px further apart, too.
    /// <para>
    /// It is resolved here and not when it is inherited, because the viewport is not known by then, and the font size can
    /// go by that. It goes by the computed font size and not by the font: an inline element that holds a block is taken
    /// out of the tree and replaced by copies, and has no parent to get a font from.
    /// </para>
    /// </remarks>
    internal double UsedWordSpacing() => UsedSpacing(WordSpacing, _wordSpacingDeclarer);

    /// <summary>What a <c>word-spacing</c>, a <c>letter-spacing</c> or a length of a text decoration comes to, which <paramref name="declarer"/> has declared.</summary>
    private double UsedSpacing(string spacing, CssBoxProperties? declarer)
    {
        // Nearly every box has the initial value.
        if (spacing == CssConstants.Normal)
            return 0;

        if (declarer != null)
        {
            spacing = EmLengthRegex().Replace(spacing, length =>
            {
                double number = double.Parse(length.Groups["number"].ValueSpan, NumberStyles.Float, CultureInfo.InvariantCulture);
                double px = number * declarer.ComputedFontSizePoints * CssMetrics.PtToPx;
                return px.ToString(CultureInfo.InvariantCulture) + "px";
            });
        }

        return ParseLengthWithLineHeight(spacing, GetEmHeight());
    }

    protected void InheritStyle(CssBox? p, bool everything)
    {
        if (p == null)
            return;

        RubyPosition = p.RubyPosition;
        RubyAlign = p.RubyAlign;
        BorderSpacing = p.BorderSpacing;
        BorderCollapse = p.BorderCollapse;
        _color = p._color;
        // A box's cascade starts here, so anything a previous pass recorded about *this* box's
        // own colour is stale by definition — the flag describes declarations, and none have been
        // applied yet.
        ColorSpecified = false;
        EmptyCells = p.EmptyCells;
        CaptionSide = p.CaptionSide;
        WhiteSpace = p.WhiteSpace;
        TextWrapStyle = p.TextWrapStyle;
        _textUnderlineOffset = p._textUnderlineOffset;
        _underlineOffsetDeclarer = p._underlineOffsetDeclarer ?? p;
        TextTransform = p.TextTransform;
        Visibility = p.Visibility;
        PointerEvents = p.PointerEvents;
        ImageAnimation = p.ImageAnimation;
        // CSS Color Adjust §2.1: `color-scheme` is an inherited property. It was read only off the
        // root element (for the canvas backdrop), which never inherits anything, so its absence
        // here went unnoticed — until an <iframe> had to be asked for its *own* used scheme to
        // decide whether the frame's canvas is opaque (§2.4, Engine.EmbeddedCanvas). Without this
        // an iframe under `html { color-scheme: dark }` reported `normal`, and WPT
        // color-scheme-iframe-background-mismatch-opaque-cross-origin-002 painted the frame
        // transparent when the schemes genuinely did differ.
        ColorScheme = p.ColorScheme;
        _textIndent = p._textIndent;
        _wordSpacing = p._wordSpacing;
        _wordSpacingDeclarer = p._wordSpacingDeclarer ?? p;
        _letterSpacing = p._letterSpacing;
        _letterSpacingDeclarer = p._letterSpacingDeclarer ?? p;
        TextAlign = p.TextAlign;
        TextAlignLast = p.TextAlignLast;
        FontFamily = p.FontFamily;
        FontFeatureSettings = p.FontFeatureSettings;
        FontVariantAlternates = p.FontVariantAlternates;
        InheritFontSize(p);
        FontSizeSpecified = false;
        FontStyle = p.FontStyle;
        FontVariant = p.FontVariant;
        FontWeight = p.FontWeight;
        ListStyleImage = p.ListStyleImage;
        ListStylePosition = p.ListStylePosition;
        ListStyleType = p.ListStyleType;
        ListStyle = p.ListStyle;
        _lineHeight = p._lineHeight;
        WordBreak = p.WordBreak;
        OverflowWrap = p.OverflowWrap;
        LineBreak = p.LineBreak;
        Direction = p.Direction;
        WritingMode = p.WritingMode;
        TextOrientation = p.TextOrientation;
        TextShadow = p.TextShadow;
        // CSS Overflow 4 §4: block-ellipsis is inherited, so the string a clamp
        // places is the one in force at the clamped container. -webkit-box-orient
        // is inherited too, matching the original WebKit property.
        BlockEllipsis = p.BlockEllipsis;
        WebkitBoxOrient = p.WebkitBoxOrient;

        // HTML Rendering §Tables: in quirks mode a <table> starts the font and text properties from
        // their initial values instead of inheriting them. Applied at the end of the inherited-value
        // copy so that the element's own declarations, which the cascade applies next, still win —
        // the spec states the reset as a UA-origin rule — and so that a descendant cell's percentage
        // font-size, resolved eagerly when it is set, resolves against the reset size.
        //
        // Deliberately not on the `everything` path. That one is a *clone* rather than an
        // inheritance: the inline-splitting code copies an already-cascaded box's own values onto
        // the two halves it splits it into, carrying the original's HtmlTag with them, so re-running
        // the reset there would throw away the author values the original had ended up with.
        if (!everything)
        {
            if (this is CssBox self)
            {
                if (TableFontInheritanceQuirk.AppliesTo(self))
                    TableFontInheritanceQuirk.Apply(self);

                // HTML Rendering §Tables, §Form controls: in any mode, `text-indent` starts anew in a <table>, an <input>, a
                // <select>, a <button> and a <textarea>. Browsers' default style has that, and the host's lacks it. In a
                // paragraph with an indent of 50px, the text in a button and in each cell of a table began 50px in, out of a
                // narrow one, and now that the indent counts in their widths, all would be 50px wider than browsers make them.
                if (_textIndent != InitialTextIndent && (self.IsFormControl || self.IsTableElement))
                    _textIndent = InitialTextIndent;
            }

            return;
        }

        BackgroundColor = p.BackgroundColor;
        BackgroundGradient = p.BackgroundGradient;
        BackgroundGradientAngle = p.BackgroundGradientAngle;
        BackgroundImage = p.BackgroundImage;
        BackgroundPosition = p.BackgroundPosition;
        BackgroundRepeat = p.BackgroundRepeat;
        BackgroundAttachment = p.BackgroundAttachment;
        BackgroundOrigin = p.BackgroundOrigin;
        BackgroundSize = p.BackgroundSize;
        _borderTopWidth = p._borderTopWidth;
        _borderRightWidth = p._borderRightWidth;
        _borderBottomWidth = p._borderBottomWidth;
        _borderLeftWidth = p._borderLeftWidth;
        _borderTopColor = p._borderTopColor;
        _borderRightColor = p._borderRightColor;
        _borderBottomColor = p._borderBottomColor;
        _borderLeftColor = p._borderLeftColor;
        OutlineWidth = p.OutlineWidth;
        OutlineStyle = p.OutlineStyle;
        _outlineColor = p._outlineColor;
        OutlineOffset = p.OutlineOffset;
        BorderTopStyle = p.BorderTopStyle;
        BorderRightStyle = p.BorderRightStyle;
        BorderBottomStyle = p.BorderBottomStyle;
        BorderLeftStyle = p.BorderLeftStyle;
        _bottom = p._bottom;
        CornerNwRadius = p.CornerNwRadius;
        CornerNeRadius = p.CornerNeRadius;
        CornerSeRadius = p.CornerSeRadius;
        CornerSwRadius = p.CornerSwRadius;
        _cornerRadius = p._cornerRadius;
        Display = p.Display;
        Float = p.Float;
        TableLayout = p.TableLayout;
        BlockSize = p.BlockSize;
        MinBlockSize = p.MinBlockSize;
        MaxBlockSize = p.MaxBlockSize;
        MinInlineSize = p.MinInlineSize;
        MaxInlineSize = p.MaxInlineSize;
        _height = p._height;
        InlineSize = p.InlineSize;
        MarginBottom = p.MarginBottom;
        MarginLeft = p.MarginLeft;
        MarginRight = p.MarginRight;
        MarginTop = p.MarginTop;
        MarginTrim = p.MarginTrim;
        _left = p._left;
        _lineHeight = p._lineHeight;
        SetOverflow(p._overflowX, p._overflowY);
        _paddingLeft = p._paddingLeft;
        _paddingBottom = p._paddingBottom;
        _paddingRight = p._paddingRight;
        _paddingTop = p._paddingTop;
        _right = p._right;
        TextDecoration = p.TextDecoration;
        TextDecorationStyle = p.TextDecorationStyle;
        TextDecorationThickness = p.TextDecorationThickness;
        TextDecorationColor = p.TextDecorationColor;
        _top = p._top;
        Position = p.Position;
        VerticalAlign = p.VerticalAlign;
        _width = p._width;
        MaxWidth = p.SpecifiedMaxWidth;
        MinWidth = p.SpecifiedMinWidth;
        IsMinWidthSpecified = p.IsMinWidthSpecified;
        MinHeight = p.SpecifiedMinHeight;
        IsMinHeightSpecified = p.IsMinHeightSpecified;
        MaxHeight = p.SpecifiedMaxHeight;
        IntrinsicReplacedSize = p.IntrinsicReplacedSize;
        ObjectFit = p.ObjectFit;
        ObjectPosition = p.ObjectPosition;
        Opacity = p.Opacity;
        BoxShadow = p.BoxShadow;
        MixBlendMode = p.MixBlendMode;
        BackgroundBlendMode = p.BackgroundBlendMode;
        Filter = p.Filter;
        Isolation = p.Isolation;
        BoxSizing = p.BoxSizing;
        BackgroundClip = p.BackgroundClip;
        ClipPath = p.ClipPath;
        Clip = p.Clip;
        FlexDirection = p.FlexDirection;
        FlexGrow = p.FlexGrow;
        FlexShrink = p.FlexShrink;
        FlexBasis = p.FlexBasis;
        FlexWrap = p.FlexWrap;
        Order = p.Order;
        JustifyContent = p.JustifyContent;
        JustifyItems = p.JustifyItems;
        AlignItems = p.AlignItems;
        AlignContent = p.AlignContent;
        JustifySelf = p.JustifySelf;
        AlignSelf = p.AlignSelf;
        RowGap = p.RowGap;
        ColumnGap = p.ColumnGap;
    }

    protected void InvalidateFontDependentValues()
    {
        _actualFont = null;
        _actualHeight = double.NaN;
        _actualWidth = double.NaN;
        _actualPaddingTop = double.NaN;
        _actualPaddingBottom = double.NaN;
        _actualPaddingRight = double.NaN;
        _actualPaddingLeft = double.NaN;
        _actualMarginTop = double.NaN;
        _actualMarginBottom = double.NaN;
        _actualMarginRight = double.NaN;
        _actualMarginLeft = double.NaN;
        _actualLineHeight = double.NaN;
        _actualTextIndent = double.NaN;
        _actualBorderTopWidth = double.NaN;
        _actualBorderRightWidth = double.NaN;
        _actualBorderBottomWidth = double.NaN;
        _actualBorderLeftWidth = double.NaN;
        // Outline width/offset resolve against the em height, so they are
        // font-dependent and must be re-resolved when the font changes.
        _actualOutlineWidth = double.NaN;
        _actualOutlineOffset = double.NaN;
        // A cached em/ex-based min/max width is font-dependent too.
        _actualMaxWidth = double.NaN;
        _actualMinWidth = double.NaN;
        _actualCornerNw = double.NaN;
        _actualCornerNe = double.NaN;
        _actualCornerSw = double.NaN;
        _actualCornerSe = double.NaN;
        _actualBorderSpacingHorizontal = double.NaN;
        _actualBorderSpacingVertical = double.NaN;
    }

    [GeneratedRegex(@"var\(\s*(--[A-Za-z0-9_-]+)\s*(?:,\s*([^)]+))?\)", RegexOptions.IgnoreCase)]
    private static partial Regex CssRegex();

    /// <summary>A length in <c>em</c>, alone or in a calculation, but none in <c>rem</c>.</summary>
    [GeneratedRegex(@"(?<![\w.])(?<number>(\d+\.?\d*|\.\d+)(e[+-]?\d+)?)em(?!\w)", RegexOptions.IgnoreCase)]
    private static partial Regex EmLengthRegex();
}
