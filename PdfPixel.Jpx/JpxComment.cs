namespace PdfPixel.Jpx;

/// <summary>
/// Represents a comment from COM marker segment.
/// </summary>
public sealed class JpxComment
{
    /// <summary>
    /// Gets or sets the registration value.
    /// </summary>
    public JpxCommentRegistration Registration { get; internal set; }

    /// <summary>
    /// Gets or sets the comment data.
    /// </summary>
    public byte[] Data { get; internal set; } = [];

    /// <summary>
    /// Gets or sets the index of the tile whose tile-part header contains the comment.
    /// Null for a comment of the main header.
    /// </summary>
    public int? TileIndex { get; internal set; }
}
