using Broiler.CSS;
using System;
using System.Drawing;


namespace Broiler.Layout.Engine;

internal sealed class CssBoxHr : CssBox
{
    public CssBoxHr(CssBox? parent, HtmlTag tag, Uri baseUrl) : base(parent, tag, baseUrl) => Display = CssConstants.Block;

    protected override void PerformLayoutImp(ILayoutEnvironment g)
    {
        // This override does not chain to the base, so it needs its own reset — see
        // CssBox.ResetCollapsedMarginState. It calls MarginTopCollapse below like any other block.
        ResetCollapsedMarginState();

        if (Display == CssConstants.None)
            return;

        RectanglesReset();

        // As wide as any block, and with its side margins solved for what that leaves of its container.
        ResolveBlockUsedWidth(g);

        double width = Size.Width;

        // A page of no given width is laid out in unbounded space first.
        if (width >= 9999)
            width = GetMinimumWidth();

        var prevSibling = LayoutBoxUtils.GetPreviousSibling(this);
        double left = ContainingBlock.Location.X + ContainingBlock.ActualPaddingLeft + ActualMarginLeft + ContainingBlock.ActualBorderLeftWidth;
        double marginCollapse = MarginTopCollapse(prevSibling);
        double top = (prevSibling == null && ParentBox != null ? ParentBox.ClientTop : ParentBox == null ? Location.Y : 0) + marginCollapse + (prevSibling != null ? prevSibling.PlacedBottom + prevSibling.ActualBorderBottomWidth : 0);

        Location = new PointF((float)left, (float)top);
        ActualBottom = top;

        // One pixel, with the zoom, as the borders below get it.
        double pixel = EffectiveZoom;
        double height = ActualHeight;

        if (height < pixel)
            height = Size.Height + ActualBorderTopWidth + ActualBorderBottomWidth;

        if (height < pixel)
            height = 2 * pixel;

        if (height <= 2 * pixel && ActualBorderTopWidth < 1 && ActualBorderBottomWidth < 1)
        {
            BorderTopStyle = BorderBottomStyle = CssConstants.Solid;
            BorderTopWidth = "1px";
            BorderBottomWidth = "1px";
        }

        Size = new SizeF((float)width, (float)height);

        ActualBottom = Location.Y + ActualPaddingTop + ActualPaddingBottom + height;
    }
}