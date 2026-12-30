using PdfPixel.Objects;
using PdfPixel.Parsing;
using System;
using System.Collections.Generic;

namespace PdfPixel.Signatures;

/// <summary>
/// A digital signature or a document timestamp, as recorded in the file. Nothing in it is verified.
/// </summary>
public sealed class PdfSignature
{
    private PdfSignature(PdfDictionary dictionary)
    {
        Type = dictionary.GetNameOrDefault(PdfTokens.TypeKey).AsEnum<PdfSignatureType>();
        Filter = dictionary.GetName(PdfTokens.FilterKey);
        RawSubFilter = dictionary.GetName(PdfTokens.SubFilterKey);
        SubFilter = RawSubFilter?.AsEnum<PdfSignatureSubFilter>();
        Contents = dictionary.GetString(PdfTokens.ContentsKey);
        Certificates = ReadCertificates(dictionary.GetValue(PdfTokens.CertificatesKey));
        ByteRanges = ReadByteRanges(dictionary.GetArray(PdfTokens.ByteRangeKey));
        References = PdfSignatureReference.GetReferences(dictionary.GetArray(PdfTokens.SignatureReferencesKey));
        Changes = PdfSignatureChanges.FromArray(dictionary.GetArray(PdfTokens.SignatureChangesKey));
        SignerName = dictionary.GetString(PdfTokens.NameKey);
        SigningDate = PdfDateParser.ParsePdfDate(dictionary.GetString(PdfTokens.ModificationDateKey));
        Location = dictionary.GetString(PdfTokens.LocationKey);
        Reason = dictionary.GetString(PdfTokens.ReasonKey);
        ContactInformation = dictionary.GetString(PdfTokens.ContactInformationKey);
        HandlerVersion = dictionary.GetInteger(PdfTokens.RKey);
        FormatVersion = dictionary.GetIntegerOrDefault(PdfTokens.VKey);
        SecondsSinceAuthentication = dictionary.GetInteger(PdfTokens.AuthenticationTimeKey);
        AuthenticationType = dictionary.GetName(PdfTokens.AuthenticationTypeKey)?.AsEnum<PdfSignatureAuthenticationType>();
    }

    /// <summary>
    /// Gets whether this is a signature or a document timestamp (/Type).
    /// </summary>
    public PdfSignatureType Type { get; }

    /// <summary>
    /// Gets the name of the preferred signature handler (/Filter), or <see langword="null"/> when absent.
    /// </summary>
    public PdfString? Filter { get; }

    /// <summary>
    /// Gets the encoding of the signature value (/SubFilter), or <see langword="null"/> when absent.
    /// </summary>
    public PdfSignatureSubFilter? SubFilter { get; }

    /// <summary>
    /// Gets <see cref="SubFilter"/> as written, or <see langword="null"/> when absent.
    /// </summary>
    public PdfString? RawSubFilter { get; }

    /// <summary>
    /// Gets the bytes of the signature value (/Contents), which may be padded with zeros, or <see langword="null"/>
    /// when absent.
    /// </summary>
    // TODO: [LOW] wrong in encrypted documents: the parser decrypts it with all strings, though it is never encrypted (7.6.2); fix together with signature validation
    public PdfString? Contents { get; }

    /// <summary>
    /// Gets the X.509 certificate chain (/Cert), the signing certificate first; empty when the certificates are in
    /// <see cref="Contents"/>.
    /// </summary>
    public IReadOnlyList<PdfString> Certificates { get; }

    /// <summary>
    /// Gets the parts of the file that are signed (/ByteRange), empty when absent.
    /// </summary>
    public IReadOnlyList<PdfSignatureByteRange> ByteRanges { get; }

    /// <summary>
    /// Gets what may change after the signing (/Reference), empty when absent.
    /// </summary>
    public IReadOnlyList<PdfSignatureReference> References { get; }

    /// <summary>
    /// Gets the changes made since the previous signature (/Changes), or <see langword="null"/> when absent.
    /// </summary>
    public PdfSignatureChanges? Changes { get; }

    /// <summary>
    /// Gets the name of the signer (/Name), or <see langword="null"/> when absent.
    /// </summary>
    public PdfString? SignerName { get; }

    /// <summary>
    /// Gets the time of the signing (/M), or <see langword="null"/> when absent.
    /// </summary>
    public DateTime? SigningDate { get; }

    /// <summary>
    /// Gets the host or the place of the signing (/Location), or <see langword="null"/> when absent.
    /// </summary>
    public PdfString? Location { get; }

    /// <summary>
    /// Gets the reason for the signing (/Reason), or <see langword="null"/> when absent.
    /// </summary>
    public PdfString? Reason { get; }

    /// <summary>
    /// Gets how to contact the signer (/ContactInfo), or <see langword="null"/> when absent.
    /// </summary>
    public PdfString? ContactInformation { get; }

    /// <summary>
    /// Gets the version of the signature handler (/R), or <see langword="null"/> when absent.
    /// </summary>
    public int? HandlerVersion { get; }

    /// <summary>
    /// Gets the version of the signature dictionary format (/V); with 1, <see cref="References"/> are critical to the
    /// validation.
    /// </summary>
    public int FormatVersion { get; }

    /// <summary>
    /// Gets the seconds between the last authentication of the signer and the signing (/Prop_AuthTime), or
    /// <see langword="null"/> when absent.
    /// </summary>
    public int? SecondsSinceAuthentication { get; }

    /// <summary>
    /// Gets how the signer was authenticated (/Prop_AuthType), or <see langword="null"/> when absent.
    /// </summary>
    public PdfSignatureAuthenticationType? AuthenticationType { get; }

    // TODO: [LOW] parse the build properties (/Prop_Build), defined by the Adobe PDF Signature Build Dictionary Specification

    /// <summary>
    /// The signature of <paramref name="dictionary"/>, or <see langword="null"/> when there is none.
    /// </summary>
    internal static PdfSignature? FromDictionary(PdfDictionary? dictionary)
    {
        if (dictionary == null)
        {
            return null;
        }

        return new PdfSignature(dictionary);
    }

    private static PdfString[] ReadCertificates(PdfValue? value)
    {
        PdfArray? certificateArray = value.AsArray();
        if (certificateArray != null)
        {
            return certificateArray.GetStrings();
        }

        PdfString? certificate = value.AsString();
        if (certificate == null)
        {
            return Array.Empty<PdfString>();
        }

        return new PdfString[] { certificate.Value };
    }

    private static List<PdfSignatureByteRange> ReadByteRanges(PdfArray? rangeArray)
    {
        List<PdfSignatureByteRange> ranges = [];
        if (rangeArray == null)
        {
            return ranges;
        }

        for (int index = 0; index + 1 < rangeArray.Count; index += 2)
        {
            long? offset = rangeArray.GetValue(index).AsLong();
            long? length = rangeArray.GetValue(index + 1).AsLong();

            if (offset != null && length != null)
            {
                ranges.Add(new PdfSignatureByteRange(offset.Value, length.Value));
            }
        }

        return ranges;
    }
}
