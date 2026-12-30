using Microsoft.Extensions.Logging;
using PdfPixel.Actions;
using PdfPixel.Color;
using PdfPixel.Color.ColorSpace;
using PdfPixel.Encryption;
using PdfPixel.Encryption.Decryption;
using PdfPixel.Files;
using PdfPixel.Fonts.Mapping;
using PdfPixel.Fonts.Substitution;
using PdfPixel.Forms;
using PdfPixel.Imaging;
using PdfPixel.Imaging.Decoding;
using PdfPixel.Memory;
using PdfPixel.Navigation;
using PdfPixel.Objects;
using PdfPixel.OptionalContent;
using PdfPixel.Parsing;
using PdfPixel.Resources;
using PdfPixel.Streams;
using PdfPixel.Tagging;
using System.Collections.Generic;
using System.IO;

namespace PdfPixel;

/// <summary>
/// Represents a parsed PDF document, exposing its pages and providing resource management for PDF processing.
/// </summary>
internal sealed class PdfDocument : IPdfDocumentInternal
{
    private readonly ILogger<PdfDocument> _logger;
    private readonly PdfNameTable _nameTable = new();
    private readonly PdfDocumentObjectCache _objectCache;
    private readonly PdfCMapCache _cMapCache;
    private readonly PdfStreamDecoder _streamDecoder;
    private readonly Stream _stream;
    private readonly PdfTreeReader _treeReader;
    private readonly PdfColorSpaceResolver _colorSpaceResolver;
    private PdfContentHost? _contentHost;

    /// <summary>
    /// Parses the document in <paramref name="fileStream"/>: its cross-reference table, catalog, pages and
    /// document-level entries.
    /// </summary>
    /// <param name="loggerFactory">The logger factory for creating loggers.</param>
    /// <param name="fontSubstitutor">The font source substituted typefaces are loaded from.</param>
    /// <param name="memoryPool">The memory pool the document rents from.</param>
    /// <param name="fileStream">The input stream containing the PDF file data.</param>
    /// <param name="onCredentialRequested">Called when the empty user password does not decrypt the document.</param>
    /// <exception cref="PdfInvalidDocumentException">Thrown if the catalog root is not found.</exception>
    /// <exception cref="PdfAuthenticationException">Thrown if no supplied credential is accepted.</exception>
    public PdfDocument(
        ILoggerFactory loggerFactory,
        IFontSubstitutor fontSubstitutor,
        PdfMemoryPool memoryPool,
        Stream fileStream,
        PdfCredentialRequestedCallback? onCredentialRequested)
    {
        LoggerFactory = loggerFactory;
        MemoryPool = memoryPool;
        ImageCache = new PdfDocumentImageCache();
        _logger = loggerFactory.CreateLogger<PdfDocument>();
        _streamDecoder = new PdfStreamDecoder(loggerFactory, memoryPool);
        FontProvider = new FontProvider(fontSubstitutor, loggerFactory);
        _objectCache = new PdfDocumentObjectCache(this);
        _colorSpaceResolver = new PdfColorSpaceResolver(this);
        _stream = fileStream;
        _cMapCache = new PdfCMapCache(_logger);
        _treeReader = new PdfTreeReader(loggerFactory.CreateLogger<PdfTreeReader>());

        Header = PdfFileHeader.FromStream(_stream);
        if (Header.Offset != 0)
        {
            _logger.LogWarning("PDF header found at offset {Offset}; declared offsets are relative to it.", Header.Offset);
        }

        PdfPageExtractor pageExtractor = new(this);
        PdfCrossReference crossReference;
        PdfDictionary catalog;
        try
        {
            crossReference = new PdfCrossReferenceParser(this).Parse();
            _objectCache.Load(crossReference.ObjectIndex);
            Decryptor = crossReference.GetDecryptor(onCredentialRequested);
            catalog = GetCatalog(crossReference);
            Destinations = PdfDestinationResolver.FromCatalog(catalog);
            OutputIntents = GetOutputIntents(catalog);
            Pages = pageExtractor.ExtractPages(catalog);
        }
        catch (PdfInvalidDocumentException ex)
        {
            _logger.LogWarning(ex, "Loading from the cross-reference table failed; starting recovery scan.");
            _objectCache.Reset();

            // The strings of the encryption dictionary are not encrypted, so it is read without a decryptor.
            Decryptor = null;
            crossReference = new PdfXrefRecoveryScanner(this).Scan();
            _objectCache.Load(crossReference.ObjectIndex);
            Decryptor = crossReference.GetDecryptor(onCredentialRequested);
            catalog = GetCatalog(crossReference);
            Destinations = PdfDestinationResolver.FromCatalog(catalog);
            OutputIntents = GetOutputIntents(catalog);
            Pages = pageExtractor.ExtractPages(catalog);
        }

        Decryptor?.AuthenticateOnOpen();

        Language = catalog.GetString(PdfTokens.LangKey);
        OptionalContentProperties = new PdfOptionalContentProperties(catalog.GetDictionary(PdfTokens.OCPropertiesKey), Language);
        StructureTree = PdfStructureTree.FromCatalog(catalog, _treeReader);
        EmbeddedFiles = PdfEmbeddedFiles.FromCatalog(catalog, _treeReader);

        Version = GetVersion(catalog);
        Extensions = PdfDeveloperExtension.FromExtensions(catalog.GetDictionary(PdfTokens.ExtensionsKey));
        PdfDictionary? information = crossReference.GetInformation();
        if (information != null)
        {
            Information = new PdfDocumentInformation(information);
        }

        Id = crossReference.Id;

        PdfDictionary? markInformation = catalog.GetDictionary(PdfTokens.MarkInfoKey);
        if (markInformation != null)
        {
            MarkInformation = new PdfMarkInformation(markInformation);
        }

        BaseUri = catalog.GetDictionary(PdfTokens.UriDictionaryKey)?.GetString(PdfTokens.BaseKey);
        PageMode = catalog.GetName(PdfTokens.PageModeKey)?.AsEnum<PdfPageMode>();
        PageLayout = catalog.GetName(PdfTokens.PageLayoutKey)?.AsEnum<PdfPageLayout>();
        NeedsRendering = catalog.GetBoolean(PdfTokens.NeedsRenderingKey);
        AssociatedFiles = PdfFileSpecification.GetFileSpecifications(catalog.GetArray(PdfTokens.AssociatedFilesKey));
        Metadata = PdfMetadata.FromDictionary(catalog);
        OpenAction = PdfOpenAction.FromCatalog(catalog, Destinations);
        Outlines = PdfOutlines.FromCatalog(catalog, Destinations, StructureTree);
        Threads = PdfThreads.FromCatalog(catalog);
        Permissions = Decryptor?.Parameters.UserAccessPermissions;
        InteractiveForm = PdfInteractiveForm.FromCatalog(catalog);

        // TODO: [LOW] parse the signature permissions (/Perms), the document security store (/DSS) and the legal attestation (/Legal)
    }

    /// <inheritdoc/>
    public ILoggerFactory LoggerFactory { get; }

    /// <inheritdoc/>
    public PdfMemoryPool MemoryPool { get; }

    /// <inheritdoc/>
    public PdfDocumentImageCache ImageCache { get; }

    PdfImageCache IPdfDocument.ImageCache => ImageCache;

    /// <inheritdoc />
    public FontProvider FontProvider { get; }

    /// <inheritdoc />
    public IReadOnlyList<IPdfPageInternal> Pages { get; }

    IReadOnlyList<IPdfPage> IPdfDocument.Pages => Pages;

    /// <inheritdoc />
    public PdfDestinationResolver Destinations { get; }

    /// <inheritdoc />
    public PdfOpenAction? OpenAction { get; }

    /// <inheritdoc />
    public PdfOptionalContentProperties OptionalContentProperties { get; }

    /// <inheritdoc />
    public PdfStructureTree StructureTree { get; }

    /// <inheritdoc />
    public PdfOutlines Outlines { get; }

    /// <inheritdoc />
    public PdfThreads Threads { get; }

    /// <inheritdoc />
    public PdfEmbeddedFiles EmbeddedFiles { get; }

    /// <inheritdoc />
    public PdfFileHeader Header { get; }

    /// <inheritdoc />
    public PdfVersion? Version { get; }

    /// <inheritdoc />
    public IReadOnlyDictionary<PdfString, IReadOnlyList<PdfDeveloperExtension>> Extensions { get; }

    /// <inheritdoc />
    public PdfDocumentInformation? Information { get; }

    /// <inheritdoc />
    public PdfFileIdentifier? Id { get; }

    /// <inheritdoc />
    public PdfString? Language { get; }

    /// <inheritdoc />
    public PdfMarkInformation? MarkInformation { get; }

    /// <inheritdoc />
    public PdfString? BaseUri { get; }

    /// <inheritdoc />
    public PdfPageMode? PageMode { get; }

    /// <inheritdoc />
    public PdfPageLayout? PageLayout { get; }

    /// <inheritdoc />
    public bool? NeedsRendering { get; }

    /// <inheritdoc />
    public IReadOnlyList<PdfFileSpecification>? AssociatedFiles { get; }

    /// <inheritdoc />
    public IReadOnlyList<PdfOutputIntent>? OutputIntents { get; }

    /// <inheritdoc />
    public PdfMetadata? Metadata { get; }

    /// <inheritdoc />
    public PdfPermissions? Permissions { get; }

    /// <inheritdoc />
    public PdfInteractiveForm? InteractiveForm { get; }

    /// <inheritdoc />
    public PdfDecryptor? Decryptor { get; }

    PdfNameTable IPdfDocumentInternal.NameTable => _nameTable;

    PdfTreeReader IPdfDocumentInternal.TreeReader => _treeReader;

    PdfDocumentObjectCache IPdfDocumentInternal.ObjectCache => _objectCache;

    PdfColorSpaceResolver IPdfDocumentInternal.ColorSpaceResolver => _colorSpaceResolver;

    IPdfContentHost IPdfDocumentInternal.ContentHost
    {
        get
        {
            if (_contentHost == null)
            {
                _contentHost = new PdfContentHost(this, PdfResourceNode.CreateEmpty(this), structuralParents: null);
            }

            return _contentHost;
        }
    }

    PdfCMapCache IPdfDocumentInternal.CMapCache => _cMapCache;

    PdfStreamDecoder IPdfDocumentInternal.StreamDecoder => _streamDecoder;

    Stream IPdfDocumentInternal.Stream => _stream;

    /// <summary>
    /// Resolves the catalog of <paramref name="crossReference"/>.
    /// </summary>
    /// <exception cref="PdfInvalidDocumentException">Thrown if the catalog root is not found.</exception>
    private PdfDictionary GetCatalog(PdfCrossReference crossReference)
    {
        PdfObject? rootObject = crossReference.GetRoot(_objectCache);
        if (rootObject == null)
        {
            throw new PdfInvalidDocumentException("Failed to parse PDF document: catalog root not found.");
        }

        return rootObject.Dictionary;
    }

    private static List<PdfOutputIntent>? GetOutputIntents(PdfDictionary catalog)
        => PdfOutputIntent.FromArray(catalog.GetArray(PdfTokens.OutputIntentsKey));

    /// <summary>
    /// The catalog /Version, or null when absent or malformed.
    /// </summary>
    private static PdfVersion? GetVersion(PdfDictionary catalog)
    {
        PdfString? catalogVersionName = catalog.GetName(PdfTokens.CatalogVersionKey);
        if (catalogVersionName == null)
        {
            return null;
        }

        return PdfVersion.Parse(catalogVersionName.Value.Value.Span);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _objectCache.Dispose();
        ImageCache.Clear();
        FontProvider.Dispose();
        _stream.Dispose();
    }
}
