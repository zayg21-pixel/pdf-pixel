using PdfPixel.Color.ColorSpace;
using PdfPixel.Geometry;
using PdfPixel.Resources;
using PdfPixel.Transparency;
using System;
using System.Collections.Generic;

namespace PdfPixel.Commands;

/// <summary>
/// How the commands of one content host are drawn (a page, form, tiling pattern cell, Type 3 glyph, annotation
/// appearance or soft mask): the matrix into the space they are drawn in, the resources of the host, the area they are
/// limited to, whether they paint in the color they are drawn with, and the transparency group they are composited as,
/// if any.
/// </summary>
public sealed class PdfGroup
{
    /// <summary>
    /// Initializes a group.
    /// </summary>
    /// <param name="isRoot">Whether the group is the page group, the root of everything a page draws.</param>
    /// <param name="matrix">The matrix from the space of the commands into the space the group is drawn in.</param>
    /// <param name="resources">
    /// The resources of the host the commands belong to, or <see langword="null"/> when they are drawn without resources.
    /// </param>
    /// <param name="transparencyGroup">
    /// The transparency group the commands are composited as, or <see langword="null"/> when they paint directly.
    /// </param>
    /// <param name="bounds">
    /// The area the commands are limited to, in the space the group is drawn in, or <see langword="null"/>.
    /// </param>
    /// <param name="uncolored">Whether the commands paint in the color of the paint the group is drawn with.</param>
    public PdfGroup(
        bool isRoot,
        in PdfMatrix matrix,
        PdfResourceNode? resources,
        PdfTransparencyGroupContext? transparencyGroup,
        PdfRectangle? bounds,
        bool uncolored)
    {
        IsRoot = isRoot;
        Matrix = matrix;
        Resources = resources;
        TransparencyGroup = transparencyGroup;
        Bounds = bounds;
        Uncolored = uncolored;
    }

    /// <summary>
    /// Gets the group of commands drawn as they are: identity matrix, no resources, no transparency group.
    /// </summary>
    public static PdfGroup Plain { get; } = new(isRoot: false, PdfMatrix.Identity, resources: null, transparencyGroup: null, bounds: null, uncolored: false);

    /// <summary>
    /// Gets whether the group is the page group, the root of everything a page draws.
    /// </summary>
    public bool IsRoot { get; }

    /// <summary>
    /// Gets the matrix from the space of the commands into the space the group is drawn in.
    /// </summary>
    public PdfMatrix Matrix { get; }

    /// <summary>
    /// Gets the resources of the host the commands belong to, or <see langword="null"/> when they are drawn without
    /// resources.
    /// </summary>
    public PdfResourceNode? Resources { get; }

    /// <summary>
    /// Gets the transparency group the commands are composited as, or <see langword="null"/> when they paint directly.
    /// </summary>
    public PdfTransparencyGroupContext? TransparencyGroup { get; }

    /// <summary>
    /// Gets the area the commands are limited to, in the space the group is drawn in, or <see langword="null"/>.
    /// </summary>
    public PdfRectangle? Bounds { get; }

    /// <summary>
    /// Gets whether the commands paint in the color of the paint the group is drawn with: an uncolored tiling pattern
    /// cell or a Type 3 glyph that sets no color.
    /// </summary>
    public bool Uncolored { get; }

    /// <summary>
    /// Returns the spot colorants <see cref="Resources"/> and their nested resources declare, one per name.
    /// </summary>
    public IReadOnlyList<PdfNamedColorant> GetSpotColorants()
    {
        if (Resources == null)
        {
            return Array.Empty<PdfNamedColorant>();
        }
        else
        {
            return Resources.GetSpotColorants();
        }
    }

    /// <inheritdoc />
    public override string ToString()
    {
        string transparency = string.Empty;

        if (TransparencyGroup != null)
        {
            transparency = $" transparency{((TransparencyGroup.Isolated) ? " isolated" : string.Empty)}{((TransparencyGroup.Knockout) ? " knockout" : string.Empty)}";
        }

        return $"group {PdfCommandFormatting.FormatMatrix(Matrix)}{transparency}{(Uncolored ? " uncolored" : string.Empty)}";
    }
}
