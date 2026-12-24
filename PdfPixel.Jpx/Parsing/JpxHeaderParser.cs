using System;
using System.Collections.Generic;
using System.IO;

namespace PdfPixel.Jpx.Parsing;

/// <summary>
/// Parses JP2 file format boxes and main header marker segments into <see cref="JpxHeader"/> data.
/// </summary>
internal static partial class JpxHeaderParser
{
    /// <summary>
    /// Parses JPEG 2000 header from the provided data.
    /// Automatically detects JP2 wrapper vs raw codestream format.
    /// </summary>
    public static JpxHeader Parse(in ReadOnlySpan<byte> data)
    {
        if (data.Length < 8)
        {
            throw new InvalidDataException("Insufficient data for JPEG 2000 header.");
        }

        JpxHeader header = new();
        List<JpxColorSpecification> colorSpecifications = [];
        List<JpxChannelDefinition> channelDefinitions = [];

        // Check if this is a JP2 file (with box structure) or raw codestream
        if (IsJp2Format(data))
        {
            ParseJp2Format(data, header, colorSpecifications, channelDefinitions);
        }
        else
        {
            header.IsRawCodestream = true;
            ParseRawCodestream(data, 0, header);
        }

        header.ColorSpecifications = colorSpecifications;
        header.ChannelDefinitions = channelDefinitions;
        header.ChannelMappings = ResolveChannelMappings(header.ChannelMappings, header.ComponentCount);

        return header;
    }
}
