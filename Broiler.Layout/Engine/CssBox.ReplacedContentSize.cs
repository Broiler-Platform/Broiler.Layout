using Broiler.CSS;
using System;
using System.Globalization;


namespace Broiler.Layout.Engine;

/// <summary>
/// How large an <c>&lt;svg&gt;</c>, an <c>&lt;iframe&gt;</c> or a <c>&lt;video&gt;</c> is by its content: with <c>max-content</c>,
/// <c>min-content</c> or <c>fit-content</c> for its <c>width</c> or its <c>height</c>, or for a limit of either, and with a
/// <c>height</c> in percent of nothing.
/// </summary>
/// <remarks>
/// <para>
/// Layout finds nothing in such a box that it could measure. Where a size is <c>auto</c>, the host gives the box a length
/// instead, 300px by 150px or what the element's attributes say. But a keyword or a percentage it leaves as it is, and that
/// came to 0: an icon with <c>width: fit-content</c> was gone, and so was a frame with <c>height: 100%</c> in a box that is as
/// high as its content.
/// </para>
/// <para>
/// A replaced box has a single size by its content, and browsers take each of the three for it (CSS Sizing 3 §5.1), whatever
/// room there is. So for the width, the keyword is that length here, as <c>stretch</c> is a percentage
/// (<see cref="StretchSize"/>), and all that reads a width goes by it. The height follows from the width that the box is laid
/// out with, and is what is in the box as far as the rest of layout can tell.
/// </para>
/// </remarks>
internal partial class CssBox
{
    /// <summary>How large a replaced element is that tells neither a size nor a ratio (CSS 2.1 §10.3.2, §10.6.2).</summary>
    private const string DefaultReplacedWidth = "300px", DefaultReplacedHeight = "150px";

    /// <summary>
    /// Whether this is one of those boxes. Not in vertical text, where it is laid out on its side, and each size is the other one
    /// until it is turned.
    /// </summary>
    private bool TellsItsSizeByAttributes =>
        (IsSvg || IsFrameOrVideo) && LayoutEnvironment is not null && !HasVerticalLines();

    /// <summary>
    /// Makes one of those boxes with <c>display: table</c> or that of a part of a table a block, and one with <c>inline-table</c>
    /// an inline-block, as Chromium does: there is nothing in a replaced element that could be a table (CSS Tables 3 §2.1).
    /// </summary>
    /// <remarks>
    /// Laid out as a table, it was as high as its content, and not as its <c>height</c> says: a frame with 30px was 150px high. By
    /// CSS Display 3 §2.4, one with the display of a part of a table would be on a line.
    /// </remarks>
    internal void LeaveOutTheTableOfAReplacedBox()
    {
        if (!IsSvg && !IsFrameOrVideo)
            return;

        if (Display == CssConstants.InlineTable)
            Display = CssConstants.InlineBlock;
        else if (Display is CssConstants.Table or CssConstants.TableCell || AnonymousTableBoxes.IsProperTableChild(Display))
            Display = CssConstants.Block;
    }

    /// <summary>
    /// Whether this is one of those boxes, an inline-block, and a block where it is: a float (CSS 2.1 §9.7), or an item of a flex
    /// container or a grid (CSS Flexbox §4, CSS Grid §6).
    /// </summary>
    /// <remarks>
    /// The host makes an inline-block of every video, after it has made blocks of these. What lays a line out gives it its width.
    /// Laid out as a float or an item, it got none, and no height by its ratio.
    /// </remarks>
    internal bool IsBlockifiedByItsPlace =>
        Display == CssConstants.InlineBlock && TellsItsSizeByAttributes
        && (Float != CssConstants.None || ParentBox is { Display: "flex" or "inline-flex" or "grid" or "inline-grid" });

    /// <inheritdoc/>
    /// <remarks>
    /// It is what the ratio of the element makes of its height. Without either, it is what the <c>width</c> attribute of an
    /// <c>&lt;svg&gt;</c> says, or 300px. An element that tells nothing but a ratio, as an <c>&lt;svg&gt;</c> with a <c>viewBox</c>
    /// alone, is as wide as there is room, and fills its containing block. To a <c>min-width</c> that is nothing, and to a
    /// <c>max-width</c> no limit. Its height holds it, and so do the limits of that.
    /// </remarks>
    protected override string WidthOfReplacedContent(string size, string initial)
    {
        if (!TellsItsSizeByAttributes)
            return initial == CssConstants.Auto ? size : initial;

        bool hasWidth = TryGetLengthOfAttribute("width", out double width);
        bool hasHeight = TryGetLengthOfAttribute("height", out double height);
        double ratio = RatioOfReplacedContent(out var edgesInRatio);

        if (!hasWidth && !hasHeight && ratio > 0)
        {
            // A row sizes its items before there is a width that such a limit of the height could go by, and it holds nothing yet.
            bool holdsByContent = !(IsFlexItem() && ParentBox!.IsRowFlexContainer());
            double most = ReplacedWidthByContent(double.PositiveInfinity, ratio, edgesInRatio, holdsByContent);

            // Only a height or a least one can make it wider than the room.
            double least = IsAutoSize(Height) && MinHeight == "0" ? 0 : ReplacedWidthByContent(0, ratio, edgesInRatio, holdsByContent);
            bool isHeld = !double.IsPositiveInfinity(most);

            if (initial == "0" || least >= most)
                return StatedLength(least);

            if (initial != CssConstants.Auto)
                return isHeld ? StatedLength(most) : initial;

            string room = StretchSize("stretch", initial, isWidth: true);

            if (!IsPercentageWidth(room))
                return room;

            string held = isHeld ? $"min({room}, {StatedLength(most)})" : room;
            return least > 0 ? $"max({StatedLength(least)}, {held})" : held;
        }

        if (!hasWidth)
            width = hasHeight && ratio > 0 ? height * ratio : ParseUsedWidth(DefaultReplacedWidth, 0);

        return StatedLength(ReplacedWidthByContent(width, ratio, edgesInRatio));

        // The padding and the borders go on top, whichever box box-sizing names.
        string StatedLength(double contentWidth) => FormatCssPx(StatedWidthOfBorderBox(ToBorderBoxWidth(contentWidth)));
    }

    /// <summary>
    /// How high the border box of this box is by what is in it, as wide as it is laid out, if it is one of those: what the ratio of
    /// the element makes of the width, or without one what the <c>height</c> attribute of an <c>&lt;svg&gt;</c> says, or 150px.
    /// </summary>
    internal bool TryGetHeightOfReplacedContent(out double borderBoxHeight)
    {
        borderBoxHeight = 0;

        if (!TellsItsSizeByAttributes || AppliesSizeContainment)
            return false;

        if (!TryGetHeightOfReplacedRatio(Size.Width, out borderBoxHeight))
        {
            borderBoxHeight = ToBorderBoxHeight(
                TryGetLengthOfAttribute("height", out double height) ? height : ParseUsedHeight(DefaultReplacedHeight, 0));
        }

        return true;
    }

    /// <summary>
    /// The least and the greatest height of the border box, <paramref name="limits"/>, with the height that such an element has by
    /// itself for one that goes by its content.
    /// </summary>
    private (double Least, double Most) WithLimitsByReplacedContent((double Least, double Most) limits) =>
        HasHeightLimitsByContent && TryGetHeightOfReplacedContent(out double height)
            ? (IsSizeByContent(MinHeightOnThePage) ? height : limits.Least, IsSizeByContent(MaxHeightOnThePage) ? height : limits.Most)
            : limits;

    /// <summary>The border-box height that the ratio of such an element makes of a border-box width, if it has one.</summary>
    private bool TryGetHeightOfReplacedRatio(double borderBoxWidth, out double borderBoxHeight)
    {
        double ratio = RatioOfReplacedContent(out var edgesInRatio);
        borderBoxHeight = 0;

        if (!(ratio > 0))
            return false;

        double width = borderBoxWidth - ToBorderBoxWidth(0) + edgesInRatio.Width;
        borderBoxHeight = ToBorderBoxHeight(Math.Max(0, width / ratio - edgesInRatio.Height));
        return true;
    }

    /// <summary>
    /// The ratio, width to height, of such an element, or 0 for none: the one it declares, that of both attributes, or that of the
    /// <c>viewBox</c> of an <c>&lt;svg&gt;</c>. Only one that is declared can be that of the border box.
    /// </summary>
    /// <param name="edgesInRatio">See <see cref="ReplacedBoxSizing.Resolve"/>.</param>
    private double RatioOfReplacedContent(out (double Width, double Height) edgesInRatio)
    {
        edgesInRatio = default;

        if (TryParseAspectRatio(AspectRatio, out double ratio) && ratio > 0)
        {
            // The host declares the ratio of a viewBox where the height is auto.
            if (!TryGetSvgViewBoxRatio(out double ratioOfViewBox) || Math.Abs(ratioOfViewBox - ratio) > 1e-6)
                edgesInRatio = EdgesInDeclaredRatio();
        }
        else if (TryGetLengthOfAttribute("width", out double width) && TryGetLengthOfAttribute("height", out double height))
            ratio = height > 0 ? width / height : 0;
        else if (!TryGetSvgViewBoxRatio(out ratio))
            TryGetPresentationalRatio(out ratio);

        return ratio;
    }

    /// <summary>
    /// The length that <paramref name="name"/>, the <c>width</c> or <c>height</c> attribute of an <c>&lt;svg&gt;</c>, gives it: a
    /// number of pixels, or a length with its unit, but no percentage (SVG 2 §8.2). Those of a frame or a video are no size of
    /// their own, but one that the host has in their style already.
    /// </summary>
    private bool TryGetLengthOfAttribute(string name, out double length)
    {
        length = 0;

        if (!IsSvg)
            return false;

        string value = GetAttribute(name).Trim();

        if (double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double pixels))
            value = FormatCssPx(pixels);

        if (!IsSizeConstraintLength(value) || value.Contains('%'))
            return false;

        length = Math.Max(0, ParseUsedWidth(value, 0));
        return double.IsFinite(length);
    }
}
