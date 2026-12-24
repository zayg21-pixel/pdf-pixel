using System;
using System.IO;

namespace PdfPixel.Fonts.Type1;

/// <summary>
/// Unwraps a PFB font program into the program itself, as a PFA-style embedding already has it. A PDF's
/// <c>FontFile</c> stream is required to be PFA (spec section 9.9), but some producers embed PFB instead.
/// </summary>
internal static class Type1PfbSegmentReader
{
    private const byte SegmentMarker = 0x80;
    private const byte SegmentTypeAscii = 1;
    private const byte SegmentTypeBinary = 2;
    private const int SegmentHeaderLength = 6;

    public static bool IsPfb(in ReadOnlySpan<byte> data)
        => data.Length >= SegmentHeaderLength && data[0] == SegmentMarker && data[1] == SegmentTypeAscii;

    /// <summary>
    /// Returns the data of the segments joined in their order, up to the end segment or the first invalid one.
    /// </summary>
    public static byte[] ExtractSegments(in ReadOnlySpan<byte> data)
    {
        using MemoryStream program = new(data.Length);
        int position = 0;

        while (position + SegmentHeaderLength <= data.Length
            && data[position] == SegmentMarker
            && (data[position + 1] == SegmentTypeAscii || data[position + 1] == SegmentTypeBinary))
        {
            int length = data[position + 2] | (data[position + 3] << 8) | (data[position + 4] << 16) | (data[position + 5] << 24);
            position += SegmentHeaderLength;

            if (length < 0 || length > data.Length - position)
            {
                break;
            }

            byte[] segment = data.Slice(position, length).ToArray();
            program.Write(segment, 0, segment.Length);
            position += length;
        }

        return program.ToArray();
    }
}
