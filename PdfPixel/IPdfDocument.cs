using Microsoft.Extensions.Logging;
using PdfPixel.Actions;
using PdfPixel.Color;
using PdfPixel.Color.ColorSpace;
using PdfPixel.Encryption;
using PdfPixel.Files;
using PdfPixel.Fonts.Substitution;
using PdfPixel.Forms;
using PdfPixel.Imaging;
using PdfPixel.Memory;
using PdfPixel.Navigation;
using PdfPixel.Objects;
using PdfPixel.OptionalContent;
using PdfPixel.Tagging;
using System;
using System.Collections.Generic;

namespace PdfPixel;

/// <summary>
/// Represents a parsed PDF document.
/// </summary>
public interface IPdfDocument : IPdfAssociatedFilesHost, IDisposable
{
    /// <summary>
    /// Gets the list of pages in the PDF document.
    /// </summary>
    IReadOnlyList<IPdfPage> Pages { get; }

    /// <summary>
    /// Gets the resolver turning the document's destinations into the targets a viewer navigates to.
    /// </summary>
    PdfDestinationResolver Destinations { get; }

    /// <summary>
    /// Gets the destination displayed or the action performed when the document is opened (/OpenAction),
    /// or <see langword="null"/> when absent.
    /// </summary>
    PdfOpenAction? OpenAction { get; }

    /// <summary>
    /// Gets the catalog /Version, or <see langword="null"/> when absent or malformed.
    /// </summary>
    PdfVersion? Version { get; }

    /// <summary>
    /// Gets the <c>%PDF-</c> file header.
    /// </summary>
    PdfFileHeader Header { get; }

    /// <summary>
    /// Gets the document information dictionary (trailer /Info), or <see langword="null"/> when absent.
    /// </summary>
    PdfDocumentInformation? Information { get; }

    /// <summary>
    /// Gets the document metadata stream (/Metadata), or <see langword="null"/> when absent.
    /// </summary>
    PdfMetadata? Metadata { get; }

    /// <summary>
    /// Gets the user access permissions (encryption /P), or <see langword="null"/> when the document is not encrypted.
    /// </summary>
    PdfPermissions? Permissions { get; }

    /// <summary>
    /// Gets how the document is displayed when opened (/PageMode), or <see langword="null"/> when absent.
    /// </summary>
    PdfPageMode? PageMode { get; }

    /// <summary>
    /// Gets the page layout used when the document is opened (/PageLayout), or <see langword="null"/> when absent.
    /// </summary>
    PdfPageLayout? PageLayout { get; }

    /// <summary>
    /// Gets the natural language of the document (/Lang), or <see langword="null"/> when absent.
    /// </summary>
    PdfString? Language { get; }

    /// <summary>
    /// Gets the document-level embedded files (/Names /EmbeddedFiles).
    /// </summary>
    PdfEmbeddedFiles EmbeddedFiles { get; }


    /// <summary>
    /// Gets the output intents of the document (/OutputIntents), or <see langword="null"/> when absent.
    /// </summary>
    IReadOnlyList<PdfOutputIntent>? OutputIntents { get; }

    /// <summary>
    /// Gets the mapping of device colors the document's output intents describe.
    /// </summary>
    PdfDeviceColorMapping DeviceColorMapping { get; }

    /// <summary>
    /// Gets the optional content (layers) properties (/OCProperties).
    /// </summary>
    PdfOptionalContentProperties OptionalContentProperties { get; }

    /// <summary>
    /// Gets the document structure tree providing per-page MCID reading order.
    /// </summary>
    PdfStructureTree StructureTree { get; }

    /// <summary>
    /// Gets the document outline (/Outlines).
    /// </summary>
    PdfOutlines Outlines { get; }

    /// <summary>
    /// Gets the article threads of the document (/Threads).
    /// </summary>
    PdfThreads Threads { get; }

    /// <summary>
    /// Gets the mark information dictionary (/MarkInfo), or <see langword="null"/> when absent.
    /// </summary>
    PdfMarkInformation? MarkInformation { get; }

    /// <summary>
    /// Gets the interactive form (/AcroForm), or <see langword="null"/> when absent.
    /// </summary>
    PdfInteractiveForm? InteractiveForm { get; }

    /// <summary>
    /// Gets whether the document's XFA form must be rendered by the viewer (/NeedsRendering),
    /// or <see langword="null"/> when absent.
    /// </summary>
    bool? NeedsRendering { get; }

    /// <summary>
    /// Gets the base URI for resolving relative URI references (/URI /Base), or <see langword="null"/> when absent.
    /// </summary>
    PdfString? BaseUri { get; }

    /// <summary>
    /// Gets the file identifier (trailer /ID), or <see langword="null"/> when absent.
    /// </summary>
    PdfFileIdentifier? Id { get; }

    /// <summary>
    /// Gets the developer extensions (/Extensions) the document uses, keyed by developer prefix name.
    /// Empty if the document declares none.
    /// </summary>
    IReadOnlyDictionary<PdfString, IReadOnlyList<PdfDeveloperExtension>> Extensions { get; }

    /// <summary>
    /// Gets the document-level font provider.
    /// </summary>
    FontProvider FontProvider { get; }

    /// <summary>
    /// Gets the logger factory used for creating loggers.
    /// </summary>
    ILoggerFactory LoggerFactory { get; }

    /// <summary>
    /// Gets the memory pool the document rents from.
    /// </summary>
    PdfMemoryPool MemoryPool { get; }

    /// <summary>
    /// Gets the images the document keeps for reuse.
    /// </summary>
    PdfImageCache ImageCache { get; }
}
