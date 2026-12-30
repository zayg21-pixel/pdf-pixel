using System;
using System.IO;

namespace PdfPixel.Pwg.Encoding;

/// <summary>
/// Compresses the rows of a page (PWG 5102.4 4.4): each run of equal rows is written once, its colors as runs of equal
/// and of different ones.
/// </summary>
internal sealed class PwgRowCompressor
{
    private const int MaximumRowRun = 256;
    private const int MaximumColorRun = 128;
    private const int DifferentColorsBase = 257;

    private readonly Stream _output;
    private readonly int _colorBytes;
    private readonly byte[] _row;
    private readonly byte[] _compressed;
    private int _rowRun;

    public PwgRowCompressor(Stream output, int rowBytes, int colorBytes)
    {
        _output = output;
        _colorBytes = colorBytes;
        _row = new byte[rowBytes];

        // The count of rows, then at most one count for each color.
        _compressed = new byte[1 + rowBytes + (rowBytes / colorBytes)];
    }

    public void WriteRow(in ReadOnlySpan<byte> row)
    {
        if (_rowRun > 0 && _rowRun < MaximumRowRun && row.SequenceEqual(_row))
        {
            _rowRun++;
        }
        else
        {
            Flush();
            row.CopyTo(_row);
            _rowRun = 1;
        }
    }

    /// <summary>
    /// Writes the rows held back to find equal ones.
    /// </summary>
    public void Flush()
    {
        if (_rowRun == 0)
        {
            return;
        }

        _compressed[0] = (byte)(_rowRun - 1);
        int length = 1;
        int colorCount = _row.Length / _colorBytes;
        int color = 0;

        while (color < colorCount)
        {
            int run = GetEqualRun(color, colorCount);
            int storedCount = 1;

            if (run == 1)
            {
                run = GetDifferentRun(color, colorCount);
                storedCount = run;
            }

            if (storedCount == 1)
            {
                _compressed[length] = (byte)(run - 1);
            }
            else
            {
                _compressed[length] = (byte)(DifferentColorsBase - run);
            }

            length++;
            _row.AsSpan(color * _colorBytes, storedCount * _colorBytes).CopyTo(_compressed.AsSpan(length));
            length += storedCount * _colorBytes;
            color += run;
        }

        _output.Write(_compressed, 0, length);
        _rowRun = 0;
    }

    private int GetEqualRun(int color, int colorCount)
    {
        int end = Math.Min(colorCount, color + MaximumColorRun);
        int next = color + 1;

        while (next < end && EqualsPrevious(next))
        {
            next++;
        }

        return next - color;
    }

    /// <summary>
    /// Returns the number of colors before the next two equal ones.
    /// </summary>
    private int GetDifferentRun(int color, int colorCount)
    {
        int end = Math.Min(colorCount, color + MaximumColorRun);
        int next = color + 1;

        while (next < end && (next + 1 == colorCount || !EqualsPrevious(next + 1)))
        {
            next++;
        }

        return next - color;
    }

    private bool EqualsPrevious(int color)
    {
        ReadOnlySpan<byte> current = _row.AsSpan(color * _colorBytes, _colorBytes);

        return current.SequenceEqual(_row.AsSpan((color - 1) * _colorBytes, _colorBytes));
    }
}
