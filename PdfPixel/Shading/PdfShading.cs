using PdfPixel.Color;
using PdfPixel.Color.ColorSpace;
using PdfPixel.Geometry;
using PdfPixel.Objects;
using PdfPixel.Parsing;
using PdfPixel.Shading.Builder;
using System;

namespace PdfPixel.Shading;

/// <summary>
/// A shading (ISO 32000-2 8.7.4.5): its color space, color function, background, bounding box and whether its function
/// is filtered, with the geometry of its type as its content. Colors stay as the shading gives them, in its color
/// space: an Indexed one keeps its indices.
/// </summary>
public sealed class PdfShading
{
    /// <summary>
    /// Initializes a shading of <paramref name="shadingType"/> with the geometry of <paramref name="content"/>.
    /// </summary>
    /// <param name="shadingType">The type of the shading, the one <paramref name="content"/> holds the geometry of.</param>
    /// <param name="colorSpace">The color space the shading's colors are given in.</param>
    /// <param name="function">
    /// The color function, giving the components of <paramref name="colorSpace"/>, or <see langword="null"/> for a mesh
    /// whose corners carry their colors.
    /// </param>
    /// <param name="background">The color painted where the shading paints nothing, or <see langword="null"/>.</param>
    /// <param name="boundingBox">The box the shading is painted within, in shading space, or <see langword="null"/>.</param>
    /// <param name="antiAlias">Whether the color function is filtered.</param>
    /// <param name="content">The geometry of the shading.</param>
    public PdfShading(
        PdfShadingType shadingType,
        PdfColorSpaceConverter colorSpace,
        PdfShadingFunction? function,
        PdfColor? background,
        PdfRectangle? boundingBox,
        bool antiAlias,
        PdfShadingContent content)
    {
        ShadingType = shadingType;
        ColorSpace = colorSpace ?? throw new ArgumentNullException(nameof(colorSpace));
        Function = function;
        Background = background;
        BoundingBox = boundingBox;
        AntiAlias = antiAlias;
        Content = content ?? throw new ArgumentNullException(nameof(content));
        Bounds = GetBounds();
    }

    /// <summary>
    /// Gets the type of the shading.
    /// </summary>
    public PdfShadingType ShadingType { get; }

    /// <summary>
    /// Gets the color space (ColorSpace) the shading's colors, its function outputs and its background are given in.
    /// </summary>
    public PdfColorSpaceConverter ColorSpace { get; }

    /// <summary>
    /// Gets the color function, or <see langword="null"/> for a mesh whose corners carry their colors.
    /// </summary>
    public PdfShadingFunction? Function { get; }

    /// <summary>
    /// Gets the color (Background) a shading pattern paints within the bounding box where the shading paints nothing,
    /// in <see cref="ColorSpace"/>, or <see langword="null"/> when it declares none; the sh operator ignores it.
    /// </summary>
    public PdfColor? Background { get; }

    /// <summary>
    /// Gets the bounding box (BBox) the shading is painted within, in shading space, or <see langword="null"/> when it
    /// declares none.
    /// </summary>
    public PdfRectangle? BoundingBox { get; }

    /// <summary>
    /// Gets whether the color function is filtered (AntiAlias).
    /// </summary>
    public bool AntiAlias { get; }

    /// <summary>
    /// Gets the geometry of the shading's type.
    /// </summary>
    public PdfShadingContent Content { get; }

    /// <summary>
    /// Gets the area the shading can paint in shading space: its content's bounds within its bounding box, or
    /// <see langword="null"/> when it can paint everywhere it is drawn through.
    /// </summary>
    public PdfRectangle? Bounds { get; }

    private PdfRectangle? GetBounds()
    {
        PdfRectangle? bounds = BoundingBox;

        if (Content.Bounds != null)
        {
            bounds = (bounds != null) ? PdfRectangle.Intersect(bounds.Value, Content.Bounds.Value) : Content.Bounds;
        }

        return bounds;
    }

    /// <summary>
    /// Returns the shading held by <paramref name="key"/> of <paramref name="dictionary"/>, decoded when it is first
    /// read and cached with the object.
    /// </summary>
    /// <param name="dictionary">Dictionary holding the shading entry.</param>
    /// <param name="key">Key of the shading entry.</param>
    /// <param name="observer">Execution observer for progress and cancellation while the shading is decoded.</param>
    /// <returns>The shading, or <see langword="null"/> when it is absent or defines no geometry.</returns>
    internal static PdfShading? GetShading(PdfDictionary dictionary, in PdfString key, IPdfExecutionObserver? observer)
        => dictionary.Document.ObjectCache.GetOrCreate(dictionary, key, shadingObject => FromObject(shadingObject, observer));

    /// <summary>
    /// Returns the color space of the shading held by <paramref name="key"/> of <paramref name="dictionary"/>, read
    /// without decoding the shading, or <see langword="null"/> when the shading or its color space is absent.
    /// </summary>
    /// <param name="dictionary">Dictionary holding the shading entry.</param>
    /// <param name="key">Key of the shading entry.</param>
    internal static PdfColorSpaceConverter? GetColorSpace(PdfDictionary dictionary, in PdfString key)
    {
        PdfDictionary? shadingDictionary = dictionary.GetObject(key)?.Dictionary;

        if (shadingDictionary == null)
        {
            return null;
        }

        return PdfShadingDictionary.ReadColorSpace(shadingDictionary);
    }

    private static PdfShading? FromObject(PdfObject shadingObject, IPdfExecutionObserver? observer)
        => PdfShadingBuilder.Build(new PdfShadingDictionary(shadingObject), observer);
}
