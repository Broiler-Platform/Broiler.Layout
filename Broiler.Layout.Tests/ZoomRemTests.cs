using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// A length in <c>rem</c> goes by the font size of the root without the <c>zoom</c> of the root, and has the zoom of its
/// own box once, which has that of the root in it.
/// </summary>
/// <remarks>
/// <para>
/// With <c>html { font-size: 62.5% }</c>, where 1rem is 10px, a <c>column-gap: 3rem</c> was 48px, and 96px with
/// <c>zoom: 2</c>, where browsers make it 30px and 60px. Where the root has a zoom and no font size of its own, a
/// <c>padding-left: 3rem</c> had that zoom twice.
/// </para>
/// <para>
/// The lengths are the ones that Chromium 159 lays out, with the same boxes.
/// </para>
/// </remarks>
public sealed class ZoomRemTests
{
    /// <summary>The zooms of the root and of the box, and what they come to in the box.</summary>
    private static readonly (string Root, string Box, double Zoom)[] Zooms =
        [("1", "1", 1), ("1", "2", 2), ("2", "1", 2), ("2", "1.5", 3)];

    [Theory]
    [InlineData("line-height", "1.5rem", 15, 24)]
    [InlineData("line-height", "calc(1rem + 1px)", 11, 17)]
    [InlineData("column-gap", "3rem", 30, 48)]
    [InlineData("column-gap", "calc(1rem + 1px)", 11, 17)]
    [InlineData("left", "3rem", 30, 48)]
    [InlineData("left", "calc(1rem + 1px)", 11, 17)]
    [InlineData("padding-left", "3rem", 30, 48)]
    [InlineData("padding-left", "calc(1rem + 1px)", 11, 17)]
    public void A_Length_In_Rem_Has_The_Zoom_Of_Its_Box_Once(string property, string length, double at10px, double at16px)
    {
        (string FontSize, double Expected)[] roots = [("10px", at10px), ("62.5%", at10px), ("16px", at16px), ("medium", at16px)];

        foreach (var (rootZoom, boxZoom, zoom) in Zooms)
        {
            foreach (var (fontSize, expected) in roots)
            {
                string root = $"font-size:{fontSize};zoom:{rootZoom}", where = $" in {root}, zoomed by {boxZoom}";
                double used = Measure(property, $"zoom:{boxZoom};{property}:{length}", root);

                Assert.Equal(Rounded(expected * zoom) + where, Rounded(used) + where);
            }
        }
    }

    /// <summary>What a flex container with two items, 10px wide, makes of a length that <paramref name="style"/> gives it.</summary>
    private static double Measure(string property, string style, string rootStyle)
    {
        var page = new LayoutTestPage("600px", scalesFont: true);
        Style(page.Root, rootStyle);
        var box = Styled(page.Block, $"display:flex;position:relative;{style}");
        var first = Styled(box, "width:10px;height:10px");
        var second = Styled(box, "width:10px;height:10px");

        bool enabled = NativeZoom.Enabled;
        NativeZoom.Enabled = true;

        try
        {
            page.Layout();

            return property switch
            {
                "line-height" => box.ActualLineHeight,
                "column-gap" => second.Location.X - first.ActualRight,
                "left" => box.Location.X,
                _ => first.Location.X - box.Location.X, // padding-left
            };
        }
        finally
        {
            NativeZoom.Enabled = enabled;
        }
    }
}
