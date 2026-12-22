using System;
using System.Collections.Generic;

namespace PdfPixel.Jpx.Parsing;

/// <summary>
/// Reads the PPM segments of a main header one tile-part at a time, in codestream order: the packet headers of each
/// tile-part follow their length in 4 bytes, and may continue in the next segments (ITU-T T.800 A.7.4).
/// </summary>
internal sealed class JpxMainPacketHeaderReader
{
    private readonly List<JpxPacketHeaderSegment> _segments;
    private int _segmentPosition;
    private int _contentPosition;

    /// <summary>
    /// Creates a reader of the specified segments, given in the order of their indices.
    /// </summary>
    public JpxMainPacketHeaderReader(List<JpxPacketHeaderSegment> segments)
        => _segments = segments ?? throw new ArgumentNullException(nameof(segments));

    /// <summary>
    /// Returns where the packet headers of the next tile-part are, empty when the segments hold no more.
    /// </summary>
    public List<JpxPacketHeaderSegment> ReadTilePart(in ReadOnlySpan<byte> codestream)
    {
        List<JpxPacketHeaderSegment> packetHeaders = [];
        uint remainingLength = ReadLength(codestream);

        while (remainingLength > 0 && MoveToContent())
        {
            JpxPacketHeaderSegment segment = _segments[_segmentPosition];
            var length = (int)Math.Min(remainingLength, segment.Length - _contentPosition);

            packetHeaders.Add(new JpxPacketHeaderSegment(segment.Index, segment.Offset + _contentPosition, length));
            _contentPosition += length;
            remainingLength -= (uint)length;
        }

        return packetHeaders;
    }

    private uint ReadLength(in ReadOnlySpan<byte> codestream)
    {
        uint length = 0;

        for (int index = 0; index < 4; index++)
        {
            if (!MoveToContent())
            {
                return 0;
            }

            length = (length << 8) | codestream[_segments[_segmentPosition].Offset + _contentPosition];
            _contentPosition++;
        }

        return length;
    }

    /// <summary>
    /// Moves past the segments read to their end, and returns whether any content is left.
    /// </summary>
    private bool MoveToContent()
    {
        while (_segmentPosition < _segments.Count && _contentPosition == _segments[_segmentPosition].Length)
        {
            _segmentPosition++;
            _contentPosition = 0;
        }

        return _segmentPosition < _segments.Count;
    }
}
