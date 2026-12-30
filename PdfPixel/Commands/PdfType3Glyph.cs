using PdfPixel.Fonts.Mapping;
using PdfPixel.Geometry;
using System;

namespace PdfPixel.Commands;

/// <summary>
/// One glyph of a Type 3 text command: its character code, the recording of its glyph description and the group it is
/// drawn through, placing it in text space and telling whether it is uncolored.
/// </summary>
public sealed class PdfType3Glyph : IPdfGroupContent
{
    /// <summary>
    /// Initializes the glyph of <paramref name="characterCode"/> drawing <paramref name="recording"/> through
    /// <paramref name="group"/>.
    /// </summary>
    /// <param name="characterCode">The character code the glyph is shown for.</param>
    /// <param name="recording">The recorded commands of the glyph description.</param>
    /// <param name="group">The group the glyph is drawn through.</param>
    public PdfType3Glyph(in PdfCharacterCode characterCode,PdfCommandRecorder recording, PdfGroup group)
    {
        CharacterCode = characterCode;
        Recording = recording ?? throw new ArgumentNullException(nameof(recording));
        Group = group ?? throw new ArgumentNullException(nameof(group));
        Bounds = PaintBounds.GetGroupBounds(recording, group);
    }

    /// <summary>
    /// Gets the character code the glyph is shown for.
    /// </summary>
    public PdfCharacterCode CharacterCode { get; }

    /// <inheritdoc />
    public PdfCommandRecorder Recording { get; }

    /// <inheritdoc />
    public PdfGroup Group { get; }

    /// <inheritdoc />
    public PdfRectangle? Bounds { get; }
}
