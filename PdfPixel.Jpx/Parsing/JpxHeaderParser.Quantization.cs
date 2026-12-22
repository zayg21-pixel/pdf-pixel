using System.Collections.Generic;

namespace PdfPixel.Jpx.Parsing;

internal static partial class JpxHeaderParser
{
    /// <summary>
    /// Parses QCD (Quantization default) marker segment.
    /// </summary>
    private static void ParseQcdSegment(ref JpxSpanReader reader, JpxHeader header)
    {
        ushort segmentLength = reader.ReadUInt16BE();

        JpxQuantization quantization = ReadQuantizationStyle(ref reader);

        int remainingBytes = segmentLength - 2 - 1; // 2 for length, 1 for style

        // Parse step sizes based on quantization type
        if (quantization.QuantizationType == JpxQuantizationType.None)
        {
            // No quantization - step sizes are 8-bit exponents
            List<ushort> stepSizes = [];
            for (int i = 0; i < remainingBytes; i++)
            {
                stepSizes.Add((ushort)(reader.ReadByte() << 8)); // Exponent in upper 8 bits
            }

            quantization.StepSizes = stepSizes.ToArray();
        }
        else
        {
            // Scalar quantization - step sizes are 16-bit values
            int numStepSizes = remainingBytes / 2;
            var stepSizes = new ushort[numStepSizes];
            for (int i = 0; i < numStepSizes; i++)
            {
                stepSizes[i] = reader.ReadUInt16BE();
            }

            quantization.StepSizes = stepSizes;

            // Skip any odd remaining byte
            if (remainingBytes % 2 == 1)
            {
                reader.Skip(1);
            }
        }

        header.Quantization = quantization;
    }

    /// <summary>
    /// Parses QCC (Quantization component) marker segment.
    /// </summary>
    private static void ParseQccSegment(ref JpxSpanReader reader, JpxHeader header)
    {
        ushort segmentLength = reader.ReadUInt16BE();

        ushort componentIndex;

        if (header.ComponentCount < 257)
        {
            componentIndex = reader.ReadByte();
        }
        else
        {
            componentIndex = reader.ReadUInt16BE();
        }

        JpxQuantization quantization = ReadQuantizationStyle(ref reader);

        int consumedBytes = ((header.ComponentCount < 257) ? 1 : 2) + 1; // Component index + style
        int remainingBytes = segmentLength - 2 - consumedBytes;

        // Parse step sizes (similar to QCD)
        if (quantization.QuantizationType == JpxQuantizationType.None)
        {
            List<ushort> stepSizes = [];
            for (int i = 0; i < remainingBytes; i++)
            {
                stepSizes.Add((ushort)(reader.ReadByte() << 8));
            }

            quantization.StepSizes = stepSizes.ToArray();
        }
        else
        {
            int numStepSizes = remainingBytes / 2;
            var stepSizes = new ushort[numStepSizes];
            for (int i = 0; i < numStepSizes; i++)
            {
                stepSizes[i] = reader.ReadUInt16BE();
            }

            quantization.StepSizes = stepSizes;

            if (remainingBytes % 2 == 1)
            {
                reader.Skip(1);
            }
        }

        if (componentIndex < header.ComponentQuantizations.Length)
        {
            header.ComponentQuantizations[componentIndex] = quantization;
        }
    }

    private static JpxQuantization ReadQuantizationStyle(ref JpxSpanReader reader)
    {
        // ITU-T T.800 Table A.28: bits 0-4 = quantization type, bits 5-7 = guard bits
        byte style = reader.ReadByte();

        return new JpxQuantization
        {
            QuantizationType = (JpxQuantizationType)(style & 0x1F),
            GuardBits = style >> 5
        };
    }
}
