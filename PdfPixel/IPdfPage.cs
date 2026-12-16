using PdfPixel.Geometry;
using PdfPixel.Files;
using PdfPixel.Navigation;
using System;
using System.Collections.Generic;
using PdfPixel.Actions;
using PdfPixel.Commands;
using PdfPixel.Imaging;
using PdfPixel.Measures;
using PdfPixel.Objects;
using PdfPixel.Annotations;
using PdfPixel.Color;
using PdfPixel.Color.ColorSpace;
using PdfPixel.Color.Paint;

namespace PdfPixel;

/// <summary>
/// Represents a single PDF page, exposing its geometry, metadata, and rendering operations.
/// </summary>
public interface IPdfPage : IPdfAssociatedFilesHost
{
    /// <summary>
    /// 1-based index of this page within the document.
    /// </summary>
    int PageNumber { get; }

    /// <summary>
    /// Gets the resolved page label for this page (may be null if not present in the document).
    /// </summary>
    PdfString PageLabel { get; }

    /// <summary>
    /// Resolved MediaBox rectangle.
    /// </summary>
    PdfRectangle MediaBox { get; }

    /// <summary>
    /// Resolved CropBox rectangle.
    /// </summary>
    PdfRectangle CropBox { get; }

    /// <summary>
    /// Normalized page rotation in degrees (0, 90, 180, 270).
    /// </summary>
    int Rotation { get; }

    /// <summary>
    /// Size of a default user space unit in multiples of 1/72 inch (/UserUnit); 1 when absent.
    /// </summary>
    float UserUnit { get; }

    /// <summary>
    /// Resolved BleedBox rectangle: defaults to <see cref="CropBox"/>, intersected with <see cref="MediaBox"/>.
    /// </summary>
    PdfRectangle BleedBox { get; }

    /// <summary>
    /// Resolved TrimBox rectangle: defaults to <see cref="CropBox"/>, intersected with <see cref="MediaBox"/>.
    /// </summary>
    PdfRectangle TrimBox { get; }

    /// <summary>
    /// Resolved ArtBox rectangle: defaults to <see cref="CropBox"/>, intersected with <see cref="MediaBox"/>.
    /// </summary>
    PdfRectangle ArtBox { get; }

    /// <summary>
    /// Thumbnail image of the page (/Thumb), or <see langword="null"/> when absent.
    /// </summary>
    PdfImage? Thumbnail { get; }

    /// <summary>
    /// Page metadata stream (/Metadata), or <see langword="null"/> when absent.
    /// </summary>
    PdfMetadata? Metadata { get; }


    /// <summary>
    /// Date the page contents were most recently modified (/LastModified), or <see langword="null"/> when absent.
    /// </summary>
    DateTime? LastModified { get; }

    /// <summary>
    /// Key of the page's entry in the structural parent tree (/StructParents), or <see langword="null"/> when absent.
    /// </summary>
    int? StructuralParents { get; }

    /// <summary>
    /// Tab order used for annotations on the page (/Tabs), or <see langword="null"/> when absent.
    /// </summary>
    PdfTabOrder? Tabs { get; }

    /// <summary>
    /// Maximum number of seconds the page is displayed during presentations before advancing (/Dur),
    /// or <see langword="null"/> when the page does not advance automatically.
    /// </summary>
    float? Duration { get; }

    /// <summary>
    /// Name of the named page the page was created from (/TemplateInstantiated), or <see langword="null"/> when absent.
    /// </summary>
    PdfString? TemplateInstantiated { get; }

    /// <summary>
    /// Digital identifier of the page's parent Web Capture content set (/ID), or <see langword="null"/> when absent.
    /// </summary>
    PdfString? Id { get; }

    /// <summary>
    /// Preferred zoom factor of the page (/PZ), or <see langword="null"/> when absent.
    /// </summary>
    float? PreferredZoom { get; }

    /// <summary>
    /// Actions performed when the page is opened or closed (/AA), or <see langword="null"/> when absent.
    /// </summary>
    PdfPageAdditionalActions? AdditionalActions { get; }

    /// <summary>
    /// Article beads on the page (/B) in drawing order. Empty if the page has none.
    /// </summary>
    IReadOnlyList<PdfBead> Beads { get; }

    /// <summary>
    /// Viewports on the page (/VP) in drawing order. Empty if the page has none.
    /// </summary>
    IReadOnlyList<PdfViewport> Viewports { get; }

    /// <summary>
    /// Gets the output intents in effect for the page: its own (/OutputIntents), which replace the document's,
    /// otherwise the document's; <see langword="null"/> when neither has any.
    /// </summary>
    IReadOnlyList<PdfOutputIntent>? OutputIntents { get; }

    /// <summary>
    /// Gets the mapping of device colors the output intents in effect for the page describe, the document's when the
    /// page has no output intents of its own.
    /// </summary>
    PdfDeviceColorMapping DeviceColorMapping { get; }

    /// <summary>
    /// Returns the annotations of the page (/Annots) in array order, each bound to the page.
    /// </summary>
    IReadOnlyList<PdfPageAnnotation> GetAnnotations();

    /// <summary>
    /// Render the page content via the command processor.
    /// </summary>
    /// <param name="processor">The command processor to emit drawing commands to.</param>
    /// <param name="renderingParameters">Parameters for PDF page rendering.</param>
    /// <param name="observer">Execution observer to notify on long-running operations.</param>
    void Render(IPdfCommandProcessor processor, PdfRenderingParameters renderingParameters, IPdfExecutionObserver observer);

    /// <summary>
    /// Returns the command that draws <paramref name="content"/> as the page group over the paper.
    /// </summary>
    /// <param name="content">The recording drawn as the page group.</param>
    /// <param name="paperPaint">The opaque paint of the paper the page group is composited onto, filling the clip.</param>
    DrawGroupCommand CreatePageGroup(PdfCommandRecorder content, PdfPaint paperPaint);
}
