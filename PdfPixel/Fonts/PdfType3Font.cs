using Microsoft.Extensions.Logging;
using PdfPixel.Commands;
using PdfPixel.Fonts.Mapping;
using PdfPixel.Geometry;
using PdfPixel.Memory;
using PdfPixel.Objects;
using PdfPixel.Parsing;
using PdfPixel.Rendering;
using PdfPixel.Rendering.Operators;
using PdfPixel.Resources;
using PdfPixel.Tagging;
using System;
using System.Collections.Generic;

namespace PdfPixel.Fonts;

/// <summary>
/// Type 3 fonts (user-defined fonts)
/// Contains custom glyph definitions in PDF content streams
/// Each character is defined by a PDF content stream that draws the glyph
/// Limited to 256 characters (single-byte encoding)
/// </summary>
public sealed class PdfType3Font : PdfSingleByteFont, IDisposable
{
    private readonly IPdfDocumentInternal _document;
    private readonly Dictionary<PdfCharacterCode, PdfType3CharacterInfo> _characterInfos = [];
    private readonly List<PdfMemoryBlock> _contentBlocks = [];
    private readonly Dictionary<PdfType3CharacterInfo, PdfType3GlyphRecording> _lastRecordings = [];

    /// <summary>
    /// Constructor for Type3 fonts - lightweight operations only
    /// </summary>
    /// <param name="dictionary">PDF dictionary containing the font definition</param>
    internal PdfType3Font(PdfDictionary dictionary)
        : base(dictionary)
    {
        if (Type != PdfFontSubType.Type3)
        {
            throw new ArgumentException("Font dictionary must be Type3");
        }

        _document = dictionary.Document;
        CharacterProcedures = dictionary.GetDictionary(PdfTokens.CharProcsKey);

        PdfResourceDictionary? resources = PdfResourceDictionary.GetResourceDictionary(dictionary, PdfTokens.ResourcesKey);
        if (resources != null)
        {
            Resources = new PdfResourceNode(_document, resources, null);
        }

        FontMatrix = dictionary.GetArray(PdfTokens.FontMatrixKey).GetMatrix() ?? PdfMatrix.CreateScale(0.001f, 0.001f);

        PdfRectangle? fontBoundingBox = dictionary.GetArray(PdfTokens.FontBBoxKey).GetRectangle();

        if (fontBoundingBox != null && !fontBoundingBox.Value.IsEmpty)
        {
            FontBoundingBox = fontBoundingBox;
        }

        Widths.RescaleWidths(FontMatrix.ScaleX / PdfSingleByteFontWidths.WidthToUserSpaceCoeff);

        if (Encoding.BaseEncoding == PdfEncoding.Unknown)
        {
            // Default to StandardEncoding for Type3 fonts if no encoding specified
            Encoding.UpdateEncoding(PdfEncoding.StandardEncoding);
        }
    }

    /// <summary>
    /// Type 3 fonts do not use an embedded typeface; always returns <see langword="null"/>.
    /// Glyphs are rendered from PDF content streams rather than a conventional typeface.
    /// </summary>
    protected internal override IPdfTypeface? Typeface => null;

    /// <summary>
    /// Type 3 glyphs are never shaped against a typeface, substitute or otherwise; always returns
    /// <see langword="false"/>.
    /// </summary>
    protected internal override bool IsSubstitutedFont => false;

    /// <summary>
    /// Character procedures dictionary containing glyph definitions
    /// Each entry maps a character name to a content stream that draws the glyph
    /// Set during construction - lightweight operation
    /// </summary>
    public PdfDictionary? CharacterProcedures { get; }

    /// <summary>
    /// Font transformation matrix (required for Type3 fonts)
    /// Maps from glyph space to text space
    /// </summary>
    public PdfMatrix FontMatrix { get; }

    /// <summary>
    /// Font bounding box in glyph coordinate space (required for Type3 fonts per PDF spec §9.6.5, Table 110).
    /// Used as the recording bounds for d0 glyphs that do not define a per-glyph bounding box via d1.
    /// <see langword="null"/> when the font declares none or all four of its values are zero, which makes no assumption
    /// about glyph sizes.
    /// </summary>
    public PdfRectangle? FontBoundingBox { get; }

    /// <summary>
    /// The font's resource dictionary (/Resources), or <see langword="null"/> when absent.
    /// </summary>
    internal PdfResourceNode? Resources { get; }

    /// <summary>
    /// Gets the character procedure and the d0/d1 metrics of a Type 3 character. They do not depend on the
    /// graphics state, so they are read once per character code.
    /// </summary>
    public PdfType3CharacterInfo GetCharacterInfo(in PdfCharacterCode charCode)
    {
        if (_characterInfos.TryGetValue(charCode, out PdfType3CharacterInfo? cached))
        {
            return cached;
        }

        PdfType3CharacterInfo info = ReadCharacterInfo(charCode);
        _characterInfos[charCode] = info;

        return info;
    }

    /// <summary>
    /// Returns the box a character's glyph is drawn within, in glyph space: the one its d1 declares when that box has
    /// an area, otherwise the font's; <see langword="null"/> when neither gives one.
    /// </summary>
    internal PdfRectangle? GetGlyphBoundingBox(PdfType3CharacterInfo info)
    {
        PdfRectangle? boundingBox = info.Description.BoundingBox;

        if (boundingBox != null && boundingBox.Value.HasArea)
        {
            return boundingBox;
        }
        else
        {
            return FontBoundingBox;
        }
    }

    /// <summary>
    /// Returns the resources the glyph descriptions of this font resolve against when shown in
    /// <paramref name="state"/>: the font's own /Resources, otherwise those of the page it is used on (ISO 32000-2
    /// 9.6.4, 7.8.3), which <paramref name="state"/> inherits.
    /// </summary>
    internal PdfResourceNode GetGlyphResources(PdfGraphicsState state)
    {
        // A font with /Resources is self-contained like a tiling pattern: those resources hold everything its glyph
        // descriptions use (7.8.3), so they are also what forms and Type 3 fonts without resources inside a glyph
        // inherit. Without its own, the font takes the page's, never those of the form that shows the text.
        return Resources ?? state.InheritedResources;
    }

    /// <summary>
    /// Records the glyph description of a Type 3 character shown in <paramref name="sourceState"/>. The glyph inherits
    /// the graphics state of the text-showing operator aside from the CTM; the character's last recording is returned
    /// again while the state it inherits records the same.
    /// </summary>
    /// <param name="info">The character, from <see cref="GetCharacterInfo"/>.</param>
    /// <param name="renderer">Renderer executing the glyph description.</param>
    /// <param name="sourceState">Graphics state of the text-showing operator.</param>
    /// <param name="glyphToUser">Matrix mapping the glyph space of this character into the user space of <paramref name="sourceState"/>.</param>
    /// <returns>The glyph recorded in glyph space, or null when the character is undefined or recursive.</returns>
    internal PdfCommandRecorder? RecordCharacter(PdfType3CharacterInfo info, PdfRenderer renderer, PdfGraphicsState sourceState, in PdfMatrix glyphToUser)
    {
        PdfMemoryBlock? content = info.Content;

        if (content == null || sourceState.RecursionGuard.Contains(info.ObjectNumber))
        {
            return null;
        }

        PdfResourceNode glyphResources = GetGlyphResources(sourceState);
        PdfContentHost glyphHost = new(_document, glyphResources, null);

        // The glyph box clips the glyph wherever it is shown; without one, the clip mapped into glyph space does.
        PdfRectangle? glyphBounds = GetGlyphBoundingBox(info);
        PdfRectangle glyphClipBounds;
        if (glyphBounds != null)
        {
            glyphClipBounds = glyphBounds.Value;
        }
        else
        {
            glyphClipBounds = sourceState.CTM.PreConcat(glyphToUser).Invert().MapRect(sourceState.ClipBounds);
        }

        PdfGraphicsState charState = sourceState.CloneForType3Glyph(glyphResources, glyphClipBounds);

        if (_lastRecordings.TryGetValue(info, out PdfType3GlyphRecording? lastRecording)
            && lastRecording.Matches(charState))
        {
            return lastRecording.Recording;
        }

        sourceState.RecursionGuard.Add(info.ObjectNumber);

        PdfContentStreamRenderer contentRenderer = new(renderer, glyphHost);
        PdfParseContext parseContext = new(content.Value.Span, _document);
        PdfCommandRecorder recorder = new();

        PdfContentStreamScope contentStreamScope = new(PdfContentStreamType.Type3Glyph);
        recorder.Process(new BeginScopeCommand(contentStreamScope));
        contentRenderer.RenderContext(recorder, parseContext, charState.Clone());
        recorder.Process(new EndScopeCommand());

        sourceState.RecursionGuard.Remove(info.ObjectNumber);
        _lastRecordings[info] = new PdfType3GlyphRecording(recorder, charState, info.Description);

        return recorder;
    }

    private PdfType3CharacterInfo ReadCharacterInfo(in PdfCharacterCode charCode)
    {
        if (CharacterProcedures == null)
        {
            return PdfType3CharacterInfo.Undefined;
        }

        PdfString charName = GetCharacterName(charCode);
        if (charName.IsEmpty)
        {
            return PdfType3CharacterInfo.Undefined;
        }

        PdfObject? charObject = CharacterProcedures.GetObject(charName);
        if (charObject == null || charObject.Reference == null)
        {
            return PdfType3CharacterInfo.Undefined;
        }

        PdfMemoryBlock streamBlock = charObject.Stream.DecodeAsMemory((int)PdfMemoryCategory.Type3Glyphs);
        if (streamBlock.Length == 0)
        {
            streamBlock.Dispose();
            return PdfType3CharacterInfo.Undefined;
        }

        _contentBlocks.Add(streamBlock);

        var description = PdfType3GlyphDescription.Parse(streamBlock.Span, _document);

        return new PdfType3CharacterInfo(streamBlock, charObject.Reference.Value.ObjectNumber, description);
    }

    /// <summary>
    /// Converts a character code to a character name based on the encoding.
    /// </summary>
    private PdfString GetCharacterName(in PdfCharacterCode charCode) => Encoding.GetNameByCode((byte)charCode.Value).ToPdfString();

    /// <summary>
    /// Gets the advance width for the specified character code in a Type3 font.
    /// A code the font's /Widths array does not cover has a width of zero.
    /// </summary>
    /// <param name="code">The character code to retrieve the width for.</param>
    /// <returns>The advance width in user space units.</returns>
    public override float? GetWidth(in PdfCharacterCode code) => base.GetWidth(code) ?? 0f;

    /// <summary>
    /// Gets the glyph ID (GID) for the specified character code in a Type3 font.
    /// Type3 fonts do not use GIDs; always returns <see langword="null"/>.
    /// </summary>
    /// <param name="code">The character code to map to a glyph ID.</param>
    /// <returns>Always <see langword="null"/> for Type3 fonts.</returns>
    public override ushort? GetGid(in PdfCharacterCode code) => null;

    /// <summary>
    /// A Type3 glyph is drawn by running the character procedure its /CharProcs names for the code, so
    /// no typeface supplies its outline. A typeface is still resolved to carry the character's metrics,
    /// which come from this font's own /Widths.
    /// </summary>
    protected override PdfGlyphResolution ResolveGlyphs(in PdfCharacterCode characterCode, string? renderingUnicode)
    {
        PdfGlyphResolution resolution = SubstituteByUnicode(renderingUnicode);
        IPdfTypeface typeface = resolution.Typeface ?? FontProvider.GetFallbackTypeface(SubstitutionInfo);

        return new PdfGlyphResolution(typeface, [GetGid(characterCode)], isMappedByFont: true);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        foreach (PdfMemoryBlock block in _contentBlocks)
        {
            block.Dispose();
        }

        _contentBlocks.Clear();
        _characterInfos.Clear();
    }
}
