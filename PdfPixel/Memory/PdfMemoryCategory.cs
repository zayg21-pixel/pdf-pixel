namespace PdfPixel.Memory;

/// <summary>
/// The <see cref="PdfMemoryPool"/> categories PdfPixel rents in, 0 to 31; Snap uses 32 to 63, and 64 to 127 are left to
/// other uses.
/// </summary>
public enum PdfMemoryCategory
{
    /// <summary>
    /// Blocks without a category of their own.
    /// </summary>
    General = 0,

    /// <summary>
    /// Decoded image tiles and whole images kept by the document's image cache.
    /// </summary>
    ImageData = 1,

    /// <summary>
    /// Decoded image streams while an image is drawn.
    /// </summary>
    ImageStreams = 2,

    /// <summary>
    /// Page, form, tiling pattern and soft mask content streams while they are recorded.
    /// </summary>
    ContentStreams = 3,

    /// <summary>
    /// Decoded object streams, kept for the document's lifetime.
    /// </summary>
    ObjectStreams = 4,

    /// <summary>
    /// Embedded font programs, kept by their typefaces.
    /// </summary>
    Fonts = 5,

    /// <summary>
    /// Resources decoded and parsed once: functions, CMaps, CID to GID maps, indexed lookups, ICC profiles, meshes and
    /// JBIG2 globals.
    /// </summary>
    Resources = 6,

    /// <summary>
    /// Cross-reference streams while the file is opened.
    /// </summary>
    FileStructure = 7,

    /// <summary>
    /// Embedded files decoded for the user.
    /// </summary>
    EmbeddedFiles = 8,

    /// <summary>
    /// Type 3 glyph procedures, kept by their fonts for the document's lifetime.
    /// </summary>
    Type3Glyphs = 9,

    /// <summary>
    /// Sample and output rows of images decoded whole, released when the decoding ends.
    /// </summary>
    ImageRows = 10
}
