using Broiler.CSS;
using System;
using System.Collections.Generic;

namespace Broiler.Layout.Engine;

internal sealed class CssSpacingBox : CssBox
{
    public CssSpacingBox(CssBox tableBox, CssBox extendedBox, int endRow, Uri baseUrl)
        : base(tableBox, new HtmlTag("none", false, new Dictionary<string, string> { { "colspan", "1" } }), baseUrl)
    {
        ExtendedBox = extendedBox;
        Display = CssConstants.None;

        EndRow = endRow;
    }

    public CssBox ExtendedBox { get; }

    /// <summary>The last row that <see cref="ExtendedBox"/> spans, counted over all of the table's.</summary>
    public int EndRow { get; }
}