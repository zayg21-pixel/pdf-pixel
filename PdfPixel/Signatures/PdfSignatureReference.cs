using PdfPixel.Objects;
using PdfPixel.Parsing;
using System.Collections.Generic;

namespace PdfPixel.Signatures;

/// <summary>
/// A rule for what may change after a document is signed.
/// </summary>
public class PdfSignatureReference
{
    private protected PdfSignatureReference(PdfDictionary dictionary, PdfSignatureTransformMethod transformMethod)
    {
        TransformMethod = transformMethod;
        DigestMethod = dictionary.GetName(PdfTokens.DigestMethodKey)?.AsEnum<PdfSignatureDigestMethod>();
        DataReference = dictionary.GetReference(PdfTokens.SignatureReferenceDataKey);
    }

    /// <summary>
    /// Gets the kind of the rule (/TransformMethod).
    /// </summary>
    public PdfSignatureTransformMethod TransformMethod { get; }

    /// <summary>
    /// Gets the digest algorithm (/DigestMethod), or <see langword="null"/> when absent.
    /// </summary>
    public PdfSignatureDigestMethod? DigestMethod { get; }

    /// <summary>
    /// Gets the reference of the object the rule applies to (/Data), or <see langword="null"/> when absent.
    /// </summary>
    public PdfReference? DataReference { get; }

    /// <summary>
    /// The signature references of <paramref name="array"/>, empty when there are none.
    /// </summary>
    internal static List<PdfSignatureReference> GetReferences(PdfArray? array)
    {
        List<PdfSignatureReference> references = [];
        if (array == null)
        {
            return references;
        }

        for (int index = 0; index < array.Count; index++)
        {
            PdfDictionary? dictionary = array.GetDictionary(index);
            if (dictionary != null)
            {
                references.Add(FromDictionary(dictionary));
            }
        }

        return references;
    }

    private static PdfSignatureReference FromDictionary(PdfDictionary dictionary)
    {
        PdfSignatureTransformMethod transformMethod = dictionary.GetNameOrDefault(PdfTokens.TransformMethodKey).AsEnum<PdfSignatureTransformMethod>();
        PdfDictionary? parameters = dictionary.GetDictionary(PdfTokens.TransformParametersKey);

        // TODO: [LOW] parse the transform parameters of usage rights (UR)
        // TODO: [LOW] parse the version of the transform parameters (/V)
        return transformMethod switch
        {
            PdfSignatureTransformMethod.DocumentModification => new PdfDocumentModificationReference(dictionary, parameters),
            PdfSignatureTransformMethod.FieldModification => new PdfFieldModificationReference(dictionary, parameters),
            _ => new PdfSignatureReference(dictionary, transformMethod)
        };
    }
}
