using System;
using System.Collections.Generic;
using System.Drawing;

namespace Broiler.Layout;

/// <summary>
/// Host-provided loader for a replaced-element or background image. Created via
/// <see cref="ILayoutEnvironment.CreateImageLoader"/>; the loaded image is an
/// opaque handle (<see cref="Image"/>) the host understands. Lets layout request
/// image loading and read intrinsic geometry without binding to a graphics
/// backend (see <c>Broiler.Layout/docs/roadmap.md</c>).
/// </summary>
public interface ILayoutImageLoader : IDisposable
{
    /// <summary>The loaded image handle, or <c>null</c> if not yet loaded or load failed.</summary>
    object? Image { get; }

    /// <summary>
    /// Sub-rectangle of the image to use, or <see cref="RectangleF.Empty"/> for the whole image.
    /// </summary>
    RectangleF Rectangle { get; }

    /// <summary>Initiates image loading from the given source.</summary>
    void LoadImage(string src, IReadOnlyDictionary<string, string>? attributes, Uri baseUrl);

    /// <summary>
    /// Makes an image of what is drawn on a <c>&lt;canvas&gt;</c>. That changes while the document stays as it is, so the document
    /// has only its number, which the host has given it, and the host knows whose number that is.
    /// </summary>
    /// <param name="id">The number.</param>
    /// <param name="size">The natural size of the canvas, and so of the image, whatever size the picture has at the moment.</param>
    /// <remarks>It is no resource that is loaded, and no policy for those applies. A host without canvases has no image for it.</remarks>
    void LoadSurface(ulong id, SizeF size) => LoadImage(string.Empty, null, s_noBase);

    private static readonly Uri s_noBase = new("about:blank");
}
