using PdfPixel.Png.Decoding;
using PdfPixel.Png.Streams;
using System;
using System.Buffers.Binary;
using System.IO;
using System.IO.Hashing;

namespace PdfPixel.Png.Parsing;

/// <summary>
/// Reads the signature and the chunks of a PNG file from a stream.
/// </summary>
internal sealed class PngChunkReader
{
    private const int BlockLength = 4096;
    private const int ChunkHeaderLength = 8;
    private const int ChunkLengthLength = 4;
    private const int CrcLength = 4;
    private const int MaxKeywordLength = 79;

    private readonly Stream _source;
    private readonly byte[] _block = new byte[BlockLength];
    private readonly Crc32 _crc = new();
    private uint _chunkType;
    private int _remaining;
    private bool _hasImageEnd;

    /// <summary>
    /// Reads the chunks up to the first image data.
    /// </summary>
    /// <exception cref="InvalidDataException">The file is not a PNG file, or a critical chunk is missing, damaged or unknown.</exception>
    public PngChunkReader(Stream source)
    {
        _source = source;

        ReadBlock(PngLayout.Signature.Length);
        if (!_block.AsSpan(0, PngLayout.Signature.Length).SequenceEqual(PngLayout.Signature))
        {
            throw new InvalidDataException("PNG file does not start with the PNG signature.");
        }

        ReadChunkHeader();
        if (_chunkType != PngChunkType.ImageHeader)
        {
            throw new InvalidDataException("PNG file does not start with an IHDR chunk.");
        }

        Info = ReadImageHeader(ReadChunkData());

        if (!MoveToImageData())
        {
            throw new InvalidDataException("PNG file holds no image data.");
        }

        if (Info.ColorType == PngColorType.IndexedColor && Info.Palette == null)
        {
            throw new InvalidDataException("Indexed-color PNG image has no PLTE chunk.");
        }
    }

    /// <summary>
    /// Gets the image header and the data of every other chunk read so far.
    /// </summary>
    public PngImageInfo Info { get; }

    /// <summary>
    /// Reads up to <paramref name="count"/> bytes of the compressed image data; returns 0 after its end.
    /// </summary>
    /// <exception cref="InvalidDataException">The file ends inside a chunk, or a critical chunk is damaged or unknown.</exception>
    public int ReadImageData(byte[] buffer, int offset, int count)
    {
        if (_remaining == 0 && !MoveToImageData())
        {
            return 0;
        }

        int read = _source.Read(buffer, offset, Math.Min(count, _remaining));
        if (read <= 0)
        {
            throw CreateTruncatedException();
        }

        _crc.Append(buffer.AsSpan(offset, read));
        _remaining -= read;

        if (_remaining == 0)
        {
            CheckCriticalCrc();
        }

        return read;
    }

    /// <summary>
    /// Reads the chunks up to IEND, skipping the image data left.
    /// </summary>
    /// <exception cref="InvalidDataException">The file ends without IEND, or a critical chunk is damaged or unknown.</exception>
    public void ReadToEnd()
    {
        while (_remaining > 0 || MoveToImageData())
        {
            ReadImageData(_block, 0, _block.Length);
        }
    }

    /// <summary>
    /// Reads chunks until one with image data starts; returns false at IEND.
    /// </summary>
    private bool MoveToImageData()
    {
        while (!_hasImageEnd)
        {
            ReadChunkHeader();

            switch (_chunkType)
            {
                case PngChunkType.ImageHeader:
                {
                    throw new InvalidDataException("PNG file holds more than one IHDR chunk.");
                }
                case PngChunkType.Palette:
                {
                    Info.Palette = ReadPalette(ReadChunkData());
                    break;
                }
                case PngChunkType.ImageData:
                {
                    if (_remaining > 0)
                    {
                        return true;
                    }

                    CheckCriticalCrc();
                    break;
                }
                case PngChunkType.ImageEnd:
                {
                    ReadChunkData();
                    _hasImageEnd = true;
                    break;
                }
                default:
                {
                    if ((_chunkType & PngChunkType.AncillaryBit) == 0)
                    {
                        throw new InvalidDataException($"PNG file holds the unknown critical chunk {FormatType(_chunkType)}.");
                    }

                    byte[] data = ReadChunkBytes();
                    if (IsCrcValid())
                    {
                        ReadAncillaryChunk(_chunkType, data, Info);
                    }

                    break;
                }
            }
        }

        return false;
    }

    private void ReadChunkHeader()
    {
        ReadBlock(ChunkHeaderLength);

        uint length = BinaryPrimitives.ReadUInt32BigEndian(_block);
        _chunkType = BinaryPrimitives.ReadUInt32BigEndian(_block.AsSpan(ChunkLengthLength));

        if (length > int.MaxValue)
        {
            throw new InvalidDataException($"PNG chunk {FormatType(_chunkType)} is longer than the PNG maximum.");
        }

        _remaining = (int)length;
        _crc.Reset();
        _crc.Append(_block.AsSpan(ChunkLengthLength, ChunkHeaderLength - ChunkLengthLength));
    }

    /// <summary>
    /// Reads the data of a critical chunk and checks its CRC.
    /// </summary>
    private byte[] ReadChunkData()
    {
        byte[] data = ReadChunkBytes();
        CheckCriticalCrc();

        return data;
    }

    private byte[] ReadChunkBytes()
    {
        // Grows as data arrives: the length of a damaged chunk may be far beyond the end of the file.
        using MemoryStream data = new();

        while (_remaining > 0)
        {
            int length = Math.Min(_remaining, _block.Length);
            ReadBlock(length);
            _crc.Append(_block.AsSpan(0, length));
            data.Write(_block, 0, length);
            _remaining -= length;
        }

        return data.ToArray();
    }

    private void CheckCriticalCrc()
    {
        if (!IsCrcValid())
        {
            throw new InvalidDataException($"PNG chunk {FormatType(_chunkType)} fails its CRC check.");
        }
    }

    private bool IsCrcValid()
    {
        uint crc = _crc.GetCurrentHashAsUInt32();
        ReadBlock(CrcLength);

        return BinaryPrimitives.ReadUInt32BigEndian(_block) == crc;
    }

    private void ReadBlock(int length)
    {
        int offset = 0;

        while (offset < length)
        {
            int read = _source.Read(_block, offset, length - offset);
            if (read <= 0)
            {
                throw CreateTruncatedException();
            }

            offset += read;
        }
    }

    private static InvalidDataException CreateTruncatedException() => new("PNG file ends before its IEND chunk.");

    private static PngImageInfo ReadImageHeader(in ReadOnlySpan<byte> data)
    {
        if (data.Length != 13)
        {
            throw new InvalidDataException($"PNG IHDR chunk holds {data.Length} bytes, expected 13.");
        }

        uint width = BinaryPrimitives.ReadUInt32BigEndian(data);
        uint height = BinaryPrimitives.ReadUInt32BigEndian(data.Slice(4));

        if (width > int.MaxValue || height > int.MaxValue)
        {
            throw new InvalidDataException($"PNG image size {width}x{height} exceeds the PNG maximum.");
        }

        PngImageInfo info = new()
        {
            Width = (int)width,
            Height = (int)height,
            BitDepth = data[8],
            ColorType = (PngColorType)data[9],
            InterlaceMethod = (PngInterlaceMethod)data[12]
        };

        PngLayout.ValidateHeader(info.Width, info.Height, info.BitDepth, info.ColorType);

        if (data[10] != 0)
        {
            throw new InvalidDataException($"PNG compression method {data[10]} is not defined.");
        }

        if (data[11] != 0)
        {
            throw new InvalidDataException($"PNG filter method {data[11]} is not defined.");
        }

        if (info.InterlaceMethod != PngInterlaceMethod.None && info.InterlaceMethod != PngInterlaceMethod.Adam7)
        {
            throw new InvalidDataException($"PNG interlace method {data[12]} is not defined.");
        }

        return info;
    }

    private static byte[] ReadPalette(in ReadOnlySpan<byte> data)
    {
        if (data.Length == 0 || data.Length % 3 != 0 || data.Length > 256 * 3)
        {
            throw new InvalidDataException($"PNG PLTE chunk holds {data.Length} bytes, not 1 to 256 entries of 3 bytes.");
        }

        return data.ToArray();
    }

    private static string FormatType(uint type)
    {
        char[] letters = [(char)(type >> 24), (char)((type >> 16) & 0xFF), (char)((type >> 8) & 0xFF), (char)(type & 0xFF)];

        return new string(letters);
    }

    /// <summary>
    /// Stores the data of a modeled ancillary chunk in <paramref name="info"/>; malformed and other chunks are left out.
    /// </summary>
    private static void ReadAncillaryChunk(uint type, in ReadOnlySpan<byte> data, PngImageInfo info)
    {
        switch (type)
        {
            case PngChunkType.Transparency:
            {
                ReadTransparency(data, info);
                break;
            }
            case PngChunkType.IccProfile:
            {
                ReadIccProfile(data, info);
                break;
            }
            case PngChunkType.SignificantBits:
            {
                int expectedLength = (info.ColorType == PngColorType.IndexedColor) ? 3 : PngLayout.GetChannelCount(info.ColorType);
                if (data.Length == expectedLength)
                {
                    info.SignificantBits = data.ToArray();
                }

                break;
            }
            case PngChunkType.Background:
            {
                ReadBackground(data, info);
                break;
            }
            case PngChunkType.PhysicalDimensions:
            {
                ReadPhysicalDimensions(data, info);
                break;
            }
            case PngChunkType.Exif:
            {
                info.Exif = data.ToArray();
                break;
            }
        }
    }

    private static void ReadTransparency(in ReadOnlySpan<byte> data, PngImageInfo info)
    {
        switch (info.ColorType)
        {
            case PngColorType.Grayscale:
            {
                if (data.Length == 2)
                {
                    info.TransparentGray = BinaryPrimitives.ReadUInt16BigEndian(data);
                }

                break;
            }
            case PngColorType.Truecolor:
            {
                if (data.Length == 6)
                {
                    info.TransparentColor = ReadRgbSample(data);
                }

                break;
            }
            case PngColorType.IndexedColor:
            {
                if (info.Palette != null && data.Length <= info.Palette.Length / 3)
                {
                    info.PaletteAlpha = data.ToArray();
                }

                break;
            }
        }
    }

    private static void ReadBackground(in ReadOnlySpan<byte> data, PngImageInfo info)
    {
        switch (info.ColorType)
        {
            case PngColorType.Grayscale:
            case PngColorType.GrayscaleAlpha:
            {
                if (data.Length == 2)
                {
                    info.BackgroundGray = BinaryPrimitives.ReadUInt16BigEndian(data);
                }

                break;
            }
            case PngColorType.Truecolor:
            case PngColorType.TruecolorAlpha:
            {
                if (data.Length == 6)
                {
                    info.BackgroundColor = ReadRgbSample(data);
                }

                break;
            }
            case PngColorType.IndexedColor:
            {
                if (data.Length == 1)
                {
                    info.BackgroundPaletteIndex = data[0];
                }

                break;
            }
        }
    }

    private static void ReadPhysicalDimensions(in ReadOnlySpan<byte> data, PngImageInfo info)
    {
        if (data.Length != 9 || data[8] > (byte)PngUnit.Meter)
        {
            return;
        }

        info.PhysicalDimensions = new PngPhysicalDimensions(
            (int)Math.Min(BinaryPrimitives.ReadUInt32BigEndian(data), int.MaxValue),
            (int)Math.Min(BinaryPrimitives.ReadUInt32BigEndian(data.Slice(4)), int.MaxValue),
            (PngUnit)data[8]);
    }

    private static void ReadIccProfile(in ReadOnlySpan<byte> data, PngImageInfo info)
    {
        int nameEnd = FindKeywordEnd(data);
        if (nameEnd < 0 || data.Length < nameEnd + 2 || data[nameEnd + 1] != 0)
        {
            return;
        }

        byte[]? profile = TryDecompress(data.Slice(nameEnd + 2));
        if (profile == null)
        {
            return;
        }

        info.IccProfileName = ReadLatin1(data.Slice(0, nameEnd));
        info.IccProfile = profile;
    }

    private static PngRgbSample ReadRgbSample(in ReadOnlySpan<byte> data)
    {
        return new(
            BinaryPrimitives.ReadUInt16BigEndian(data),
            BinaryPrimitives.ReadUInt16BigEndian(data.Slice(2)),
            BinaryPrimitives.ReadUInt16BigEndian(data.Slice(4)));
    }

    /// <summary>
    /// Returns the index of the null separator ending a keyword of 1 to 79 bytes, or -1 when there is none.
    /// </summary>
    private static int FindKeywordEnd(in ReadOnlySpan<byte> data)
    {
        int keywordEnd = data.IndexOf((byte)0);

        return (keywordEnd >= 1 && keywordEnd <= MaxKeywordLength) ? keywordEnd : -1;
    }

    private static byte[]? TryDecompress(in ReadOnlySpan<byte> data)
    {
        try
        {
            return PngZlibDecoder.Decompress(data);
        }
        catch (InvalidDataException)
        {
            return null;
        }
    }

    private static string ReadLatin1(in ReadOnlySpan<byte> data)
    {
        var characters = new char[data.Length];
        for (int index = 0; index < data.Length; index++)
        {
            characters[index] = (char)data[index];
        }

        return new string(characters);
    }
}
