using System;
using System.Buffers.Binary;
using System.Text;

namespace PdfPixel.Pwg.Encoding;

/// <summary>
/// The header of a page (PWG 5102.4 4.3).
/// </summary>
internal static class PwgPageHeader
{
    private const int Length = 1796;
    private const int TextLength = 64;
    private const int VendorDataLength = 1088;
    private const int PointsPerInch = 72;

    private const int SignatureOffset = 0;
    private const int MediaColorOffset = 64;
    private const int MediaTypeOffset = 128;
    private const int ContentOptimizationOffset = 192;
    private const int CutMediaOffset = 268;
    private const int DuplexOffset = 272;
    private const int HorizontalResolutionOffset = 276;
    private const int VerticalResolutionOffset = 280;
    private const int InsertSheetOffset = 300;
    private const int OffsetOutputOffset = 304;
    private const int LeadingEdgeOffset = 308;
    private const int MediaPositionOffset = 324;
    private const int MediaWeightOffset = 328;
    private const int CopyCountOffset = 340;
    private const int OrientationOffset = 344;
    private const int PageWidthOffset = 352;
    private const int PageHeightOffset = 356;
    private const int TumbleOffset = 368;
    private const int WidthOffset = 372;
    private const int HeightOffset = 376;
    private const int BitsPerColorOffset = 384;
    private const int BitsPerPixelOffset = 388;
    private const int BytesPerLineOffset = 392;
    private const int ColorSpaceOffset = 400;
    private const int ColorCountOffset = 420;
    private const int TotalPageCountOffset = 452;
    private const int HorizontalTransformOffset = 456;
    private const int VerticalTransformOffset = 460;
    private const int ContentBoundsOffset = 464;
    private const int BlackColorOffset = 480;
    private const int PrintQualityOffset = 484;
    private const int VendorIdentifierOffset = 508;
    private const int VendorLengthOffset = 512;
    private const int VendorDataOffset = 516;
    private const int RenderingIntentOffset = 1668;
    private const int PageSizeNameOffset = 1732;

    /// <summary>
    /// Returns the header of a page.
    /// </summary>
    /// <exception cref="ArgumentException">A value of the page does not fit its field.</exception>
    public static byte[] Create(PwgPageInfo info, int? totalPageCount)
    {
        var header = new byte[Length];

        WriteText(header, SignatureOffset, "PwgRaster");
        WriteText(header, MediaColorOffset, info.MediaColor);
        WriteText(header, MediaTypeOffset, info.MediaType);
        WriteText(header, ContentOptimizationOffset, info.ContentOptimization);
        WriteText(header, RenderingIntentOffset, info.RenderingIntent);
        WriteText(header, PageSizeNameOffset, info.PageSizeName);

        WriteInteger(header, WidthOffset, info.Width);
        WriteInteger(header, HeightOffset, info.Height);
        WriteInteger(header, HorizontalResolutionOffset, info.HorizontalResolution);
        WriteInteger(header, VerticalResolutionOffset, info.VerticalResolution);
        WriteInteger(header, PageWidthOffset, info.PageWidth ?? GetPoints(info.Width, info.HorizontalResolution));
        WriteInteger(header, PageHeightOffset, info.PageHeight ?? GetPoints(info.Height, info.VerticalResolution));
        WriteInteger(header, BitsPerColorOffset, info.BitDepth);
        WriteInteger(header, BitsPerPixelOffset, PwgLayout.GetBitsPerPixel(info.BitDepth, info.ColorType));
        WriteInteger(header, BytesPerLineOffset, PwgLayout.GetRowBytes(info.Width, info.BitDepth, info.ColorType));
        WriteInteger(header, ColorSpaceOffset, PwgLayout.GetColorSpace(info.ColorType));
        WriteInteger(header, ColorCountOffset, PwgLayout.GetComponentCount(info.ColorType));
        WriteInteger(header, TotalPageCountOffset, totalPageCount ?? 0);

        WriteBoolean(header, DuplexOffset, info.Sides != PwgSides.OneSided);
        WriteBoolean(header, TumbleOffset, info.Sides == PwgSides.TwoSidedShortEdge);
        WriteDirection(header, HorizontalTransformOffset, info.IsMirroredHorizontally);
        WriteDirection(header, VerticalTransformOffset, info.IsMirroredVertically);

        WriteInteger(header, CutMediaOffset, (int)info.CutMedia);
        WriteInteger(header, OffsetOutputOffset, (int)info.OffsetOutput);
        WriteBoolean(header, InsertSheetOffset, info.InsertSheet);
        WriteInteger(header, LeadingEdgeOffset, (int)info.LeadingEdge);
        WriteInteger(header, MediaPositionOffset, (int)info.MediaPosition);
        WriteInteger(header, MediaWeightOffset, info.MediaWeight ?? 0);
        WriteInteger(header, CopyCountOffset, info.CopyCount ?? 0);
        WriteInteger(header, OrientationOffset, (int)info.Orientation);
        WriteInteger(header, PrintQualityOffset, (int)info.PrintQuality);

        if (info.ContentBounds is PwgContentBounds bounds)
        {
            WriteInteger(header, ContentBoundsOffset, bounds.Left);
            WriteInteger(header, ContentBoundsOffset + 4, bounds.Top);
            WriteInteger(header, ContentBoundsOffset + 8, bounds.Right);
            WriteInteger(header, ContentBoundsOffset + 12, bounds.Bottom);
        }

        if (info.BlackColor is PwgRgbColor blackColor)
        {
            WriteInteger(header, BlackColorOffset, (blackColor.Red << 16) | (blackColor.Green << 8) | blackColor.Blue);
        }

        if (info.VendorData.Length > VendorDataLength)
        {
            throw new ArgumentException($"The vendor data is longer than {VendorDataLength} bytes.", nameof(info));
        }

        WriteInteger(header, VendorIdentifierOffset, info.VendorIdentifier ?? 0);
        WriteInteger(header, VendorLengthOffset, info.VendorData.Length);
        info.VendorData.Span.CopyTo(header.AsSpan(VendorDataOffset));

        return header;
    }

    private static int GetPoints(int pixels, int resolution) => (int)Math.Round((double)pixels * PointsPerInch / resolution);

    /// <summary>
    /// Writes a text padded with zeros, at least one.
    /// </summary>
    private static void WriteText(byte[] header, int offset, string? text)
    {
        if (text == null)
        {
            return;
        }

        if (text.Length >= TextLength)
        {
            throw new ArgumentException($"The text \"{text}\" is longer than {TextLength - 1} characters.", nameof(text));
        }

        for (int index = 0; index < text.Length; index++)
        {
            char character = text[index];

            if (character == '\0' || character > '\x7F')
            {
                throw new ArgumentException($"The text \"{text}\" holds characters other than ASCII.", nameof(text));
            }

            header[offset + index] = (byte)character;
        }
    }

    private static void WriteBoolean(byte[] header, int offset, bool value)
    {
        if (value)
        {
            WriteInteger(header, offset, 1);
        }
    }

    private static void WriteDirection(byte[] header, int offset, bool isMirrored)
    {
        if (isMirrored)
        {
            WriteInteger(header, offset, -1);
        }
        else
        {
            WriteInteger(header, offset, 1);
        }
    }

    private static void WriteInteger(byte[] header, int offset, int value) => BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(offset), value);
}
