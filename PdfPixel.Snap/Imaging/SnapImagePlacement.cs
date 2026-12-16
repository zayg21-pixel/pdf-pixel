using PdfPixel.Geometry;
using PdfPixel.Imaging.Processing.Pipeline;
using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Snap.Imaging;

/// <summary>
/// Places one source of an image on the device: each device pixel takes the sample of the grid the source is sized
/// to that its center maps to. The grid rows a device row reaches over the visible area are its band; rows before the
/// band of the current and every later device row are dropped.
/// </summary>
internal sealed class SnapImagePlacement : IDisposable
{
    // Grid row positions computed in float for the same device row can differ by rounding, so a band span is widened by
    // this much before its rows are counted.
    private const float RowTolerance = 1f / 1024;

    private readonly PdfImageOutputRows _rows;
    private readonly PdfMatrix _deviceToGrid;
    private readonly PdfIntegerRectangle _visibleArea;
    private readonly int _gridWidth;
    private readonly int _gridHeight;
    private readonly float _lastBandStart;

    /// <summary>
    /// Initializes the placement over <paramref name="visibleArea"/> of the grid <paramref name="rows"/> hold,
    /// <paramref name="gridWidth"/> by <paramref name="gridHeight"/> samples, device pixels mapped onto it by
    /// <paramref name="deviceToGrid"/>; the rows keep <see cref="GetKeptRowCount"/> of them, and the placement owns them.
    /// </summary>
    public SnapImagePlacement(PdfImageOutputRows rows, in PdfMatrix deviceToGrid, in PdfIntegerRectangle visibleArea, int gridWidth, int gridHeight)
    {
        _rows = rows;
        _deviceToGrid = deviceToGrid;
        _visibleArea = visibleArea;
        _gridWidth = gridWidth;
        _gridHeight = gridHeight;
        _lastBandStart = GetBandStart(deviceToGrid, visibleArea, visibleArea.Bottom - 1);
        ChannelCount = rows.ChannelCount;
    }

    public int ChannelCount { get; }

    /// <summary>
    /// Returns the grid rows a placement over <paramref name="visibleArea"/> through <paramref name="deviceToGrid"/>
    /// keeps at once, at most <paramref name="gridHeight"/>: from the first row any later device row needs to the last
    /// row of the current band. A band spanning d rows crosses at most ⌊d⌋ + 2 rows, one when it stays on one row.
    /// </summary>
    public static int GetKeptRowCount(in PdfMatrix deviceToGrid, in PdfIntegerRectangle visibleArea, int gridHeight)
    {
        float lastBandStart = GetBandStart(deviceToGrid, visibleArea, visibleArea.Bottom - 1);
        float firstSpan = GetBandEnd(deviceToGrid, visibleArea, visibleArea.Top) - Math.Min(GetBandStart(deviceToGrid, visibleArea, visibleArea.Top), lastBandStart);
        float lastSpan = GetBandEnd(deviceToGrid, visibleArea, visibleArea.Bottom - 1) - lastBandStart;
        float span = Math.Max(firstSpan, lastSpan);

        if (span == 0)
        {
            return 1;
        }
        else
        {
            return Math.Min(gridHeight, (int)Math.Floor(span + RowTolerance) + 2);
        }
    }

    /// <summary>
    /// Writes the values of device row <paramref name="y"/> from column <paramref name="left"/>, <see cref="ChannelCount"/>
    /// per pixel.
    /// </summary>
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    public void ReadRow(int y, int left, in Span<float> destination)
    {
        float keptStart = Math.Min(GetBandStart(_deviceToGrid, _visibleArea, y), _lastBandStart);

        _rows.PrepareOutputRows(ClampRow(keptStart), ClampRow(GetBandEnd(_deviceToGrid, _visibleArea, y)));

        int count = destination.Length / ChannelCount;
        Vector2 position = _deviceToGrid.MapVector2(new Vector2(left + 0.5f, y + 0.5f));
        Vector2 step = new(_deviceToGrid.ScaleX, _deviceToGrid.SkewY);

        if (step.Y == 0)
        {
            ReadGridRow(_rows.GetOutputRow(ClampRow(position.Y)), position.X, step.X, count, destination);
        }
        else
        {
            int channelCount = ChannelCount;
            ref float pixel = ref MemoryMarshal.GetReference(destination);

            for (int index = 0; index < count; index++)
            {
                ReadOnlySpan<float> row = _rows.GetOutputRow(ClampRow(position.Y));

                CopyPixel(ref Unsafe.Add(ref MemoryMarshal.GetReference(row), ClampColumn(position.X) * channelCount), ref pixel, channelCount);
                pixel = ref Unsafe.Add(ref pixel, channelCount);
                position += step;
            }
        }
    }

    /// <summary>
    /// Returns the grid row position the centers of device row <paramref name="y"/> start at, the lower of its two ends
    /// over <paramref name="visibleArea"/>.
    /// </summary>
    private static float GetBandStart(in PdfMatrix deviceToGrid, in PdfIntegerRectangle visibleArea, int y)
        => Math.Min(GetGridRow(deviceToGrid, visibleArea.Left + 0.5f, y), GetGridRow(deviceToGrid, visibleArea.Right - 0.5f, y));

    /// <summary>
    /// Returns the grid row position the centers of device row <paramref name="y"/> end at, the higher of its two ends
    /// over <paramref name="visibleArea"/>.
    /// </summary>
    private static float GetBandEnd(in PdfMatrix deviceToGrid, in PdfIntegerRectangle visibleArea, int y)
        => Math.Max(GetGridRow(deviceToGrid, visibleArea.Left + 0.5f, y), GetGridRow(deviceToGrid, visibleArea.Right - 0.5f, y));

    private static float GetGridRow(in PdfMatrix deviceToGrid, float x, int y) => deviceToGrid.MapVector2(new Vector2(x, y + 0.5f)).Y;

    /// <summary>
    /// Writes <paramref name="count"/> pixels taken from grid <paramref name="row"/>, from grid position
    /// <paramref name="column"/> on by <paramref name="columnStep"/> per pixel.
    /// </summary>
#if NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
#else
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
#endif
    private void ReadGridRow(in ReadOnlySpan<float> row, float column, float columnStep, int count, in Span<float> destination)
    {
        int channelCount = ChannelCount;
        var firstColumn = (int)MathF.Floor(column);

        if (columnStep == 1 && firstColumn >= 0 && firstColumn + count <= _gridWidth)
        {
            row.Slice(firstColumn * channelCount, count * channelCount).CopyTo(destination);
        }
        else
        {
            ref float rowStart = ref MemoryMarshal.GetReference(row);
            ref float pixel = ref MemoryMarshal.GetReference(destination);

            for (int index = 0; index < count; index++)
            {
                CopyPixel(ref Unsafe.Add(ref rowStart, ClampColumn(column) * channelCount), ref pixel, channelCount);
                pixel = ref Unsafe.Add(ref pixel, channelCount);
                column += columnStep;
            }
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void CopyPixel(ref float source, ref float destination, int channelCount)
    {
        for (int channel = 0; channel < channelCount; channel++)
        {
            Unsafe.Add(ref destination, channel) = Unsafe.Add(ref source, channel);
        }
    }

    private int ClampColumn(float column) => Math.Max(0, Math.Min(_gridWidth - 1, (int)MathF.Floor(column)));

    private int ClampRow(float row) => Math.Max(0, Math.Min(_gridHeight - 1, (int)MathF.Floor(row)));

    /// <inheritdoc />
    public void Dispose() => _rows.Dispose();
}
