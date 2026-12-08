using PdfPixel.Commands;
using PdfPixel.Content;
using PdfPixel.Geometry;
using PdfPixel.Objects;
using PdfPixel.Tagging;
using System;

namespace PdfPixel.Text;

/// <summary>
/// Extracts the text of a content tree in reading order, excluding artifacts and substituting /ActualText replacements.
/// </summary>
public sealed class PdfTextExtractor
{
    private static readonly PdfContentExtractionParameters ContentParameters = new();

    private readonly PdfValueList<PdfCharacter> _characters = new();
    private readonly PdfValueList<PdfCharacter> _actualTextCharacters = new();
    private readonly PdfTextChunker _chunker = new();

    /// <summary>
    /// Extracts the text of the content tree under <paramref name="root"/>, its characters mapped through
    /// <paramref name="matrix"/> into page coordinates, each with the angle of its baseline and its bounding box in the
    /// upright frame of that angle.
    /// </summary>
    /// <param name="root">Root of the content tree to extract.</param>
    /// <param name="matrix">Matrix mapping the space of the content tree into page coordinates.</param>
    /// <param name="properties">Properties controlling the extraction.</param>
    public PdfPageText ExtractText(PdfContentNode root, in PdfMatrix matrix, PdfTextExtractionProperties properties)
    {
        if (root == null)
        {
            throw new ArgumentNullException(nameof(root));
        }

        if (properties == null)
        {
            throw new ArgumentNullException(nameof(properties));
        }

        _characters.Clear();
        CollectCharacters(root, matrix, properties);

        return _chunker.ChunkCharacters(_characters.Items, properties);
    }

    private void CollectCharacters(PdfContentNode node, in PdfMatrix matrix, PdfTextExtractionProperties properties)
    {
        if (PdfContentExtractionUtilities.IsExcludedContentStream(node.Scope, ContentParameters))
        {
            return;
        }

        if (node.Scope is PdfMarkedContentScope markedContent)
        {
            if (markedContent.IsArtifact && !properties.IncludeArtifacts)
            {
                return;
            }

            if (properties.UseActualText)
            {
                PdfString? actualText = markedContent.ActualText ?? markedContent.StructureElement?.ActualText;
                if (actualText != null)
                {
                    AppendActualText(node, matrix, actualText.Value);
                    return;
                }
            }
        }

        foreach (PdfContentElement element in node.Elements)
        {
            switch (element.ElementType)
            {
                case PdfContentElementType.Node:
                {
                    CollectCharacters((PdfContentNode)element, matrix, properties);
                    break;
                }
                case PdfContentElementType.Item:
                {
                    AppendCharacters((PdfContentItem)element, matrix);
                    break;
                }
            }
        }
    }

    private void AppendCharacters(PdfContentItem item, in PdfMatrix matrix)
    {
        if (item.Command.ContentKind != PdfContentKind.Text)
        {
            return;
        }

        var command = (PdfContentCommand<PdfCharacter[]>)item.Command;
        PdfMatrix characterMatrix = matrix.PreConcat(item.Matrix).PreConcat(command.Matrix);

        foreach (PdfCharacter character in command.Content)
        {
            _characters.Add(MapCharacter(character, characterMatrix));
        }
    }

    /// <summary>
    /// Appends <paramref name="actualText"/> as one character covering the characters under <paramref name="node"/>, in
    /// the upright frame of the first of them.
    /// </summary>
    private void AppendActualText(PdfContentNode node, in PdfMatrix matrix, in PdfString actualText)
    {
        _actualTextCharacters.Clear();
        CollectActualTextCharacters(node, matrix, _actualTextCharacters);

        ReadOnlySpan<PdfCharacter> characters = _actualTextCharacters.Items;

        if (characters.Length > 0)
        {
            float angle = characters[0].Angle;
            PdfRectangle bounds = characters[0].BoundingBox;

            for (int index = 1; index < characters.Length; index++)
            {
                PdfCharacter character = characters[index];
                bounds = PdfRectangle.Union(bounds, PdfMatrix.CreateRotation(character.Angle - angle).MapRect(character.BoundingBox));
            }

            _characters.Add(new PdfCharacter(actualText.DecodePdfString(), bounds, angle));
        }
    }

    /// <summary>
    /// Adds the characters under <paramref name="node"/>, mapped through <paramref name="matrix"/>, to
    /// <paramref name="characters"/>.
    /// </summary>
    private static void CollectActualTextCharacters(PdfContentNode node, in PdfMatrix matrix, PdfValueList<PdfCharacter> characters)
    {
        if (PdfContentExtractionUtilities.IsExcludedContentStream(node.Scope, ContentParameters))
        {
            return;
        }

        foreach (PdfContentElement element in node.Elements)
        {
            if (element.ElementType == PdfContentElementType.Node)
            {
                CollectActualTextCharacters((PdfContentNode)element, matrix, characters);
                continue;
            }

            var item = (PdfContentItem)element;
            if (item.Command.ContentKind != PdfContentKind.Text)
            {
                continue;
            }

            var command = (PdfContentCommand<PdfCharacter[]>)item.Command;
            PdfMatrix characterMatrix = matrix.PreConcat(item.Matrix).PreConcat(command.Matrix);

            foreach (PdfCharacter character in command.Content)
            {
                characters.Add(MapCharacter(character, characterMatrix));
            }
        }
    }

    /// <summary>
    /// Returns <paramref name="character"/> mapped through <paramref name="matrix"/>: its angle the direction its
    /// baseline takes, its bounding box the area it covers in the upright frame of that angle. A matrix that collapses
    /// the baseline keeps the angle at zero.
    /// </summary>
    private static PdfCharacter MapCharacter(in PdfCharacter character, in PdfMatrix matrix)
    {
        PdfMatrix characterMatrix = matrix.PreConcat(PdfMatrix.CreateRotation(character.Angle));
        float baselineX = characterMatrix.ScaleX;
        float baselineY = characterMatrix.SkewY;
        float baselineLength = MathF.Sqrt((baselineX * baselineX) + (baselineY * baselineY));

        if (baselineLength > 0)
        {
            float cos = baselineX / baselineLength;
            float sin = baselineY / baselineLength;
            PdfMatrix toUpright = new(cos, sin, 0, -sin, cos, 0);

            return new PdfCharacter(character.Text, toUpright.PreConcat(characterMatrix).MapRect(character.BoundingBox), MathF.Atan2(sin, cos));
        }
        else
        {
            return new PdfCharacter(character.Text, characterMatrix.MapRect(character.BoundingBox), angle: 0);
        }
    }
}
