using System;
using System.Runtime.CompilerServices;

namespace PdfPixel.Geometry;

/// <summary>
/// An immutable geometric path built from move, line, cubic curve, and close segments. Segments are
/// stored in a single binary buffer: each segment is a one-byte <see cref="PdfPathSegmentType"/> tag
/// followed by its points, since the point count for every segment type is fixed and known from the tag.
/// Build one incrementally with <see cref="PdfPathBuilder"/>.
/// </summary>
public sealed class PdfPath
{
    internal const int PointSizeBytes = sizeof(float) * 2;

    private readonly ReadOnlyMemory<byte> _buffer;
    private PdfRectangle? _bounds;
    private bool? _isRectangle;

    /// <summary>
    /// Initializes a new <see cref="PdfPath"/> from an already-encoded segment buffer.
    /// </summary>
    public PdfPath(in ReadOnlyMemory<byte> buffer, PdfPathFillType fillType)
    {
        _buffer = buffer;
        FillType = fillType;
    }

    /// <summary>
    /// A path with no segments, filled by the nonzero winding rule.
    /// </summary>
    public static PdfPath Empty { get; } = new(ReadOnlyMemory<byte>.Empty, PdfPathFillType.Winding);

    /// <summary>
    /// The segments that make up this path, in drawing order.
    /// </summary>
    public PdfPathSegmentEnumerable Segments => new(_buffer.Span);

    /// <summary>
    /// Whether this path has no segments.
    /// </summary>
    public bool IsEmpty => _buffer.IsEmpty;

    /// <summary>
    /// Determines which regions are considered "inside" when this path is filled or used as a clip.
    /// </summary>
    public PdfPathFillType FillType { get; }

    /// <summary>
    /// The raw encoded segment buffer, for consumers that copy or reuse it directly (such as
    /// <see cref="PdfPathBuilder.AddPath(PdfPath)"/>).
    /// </summary>
    internal ReadOnlyMemory<byte> Buffer => _buffer;

    /// <summary>
    /// Whether the path is one closed axis-aligned rectangle: a single subpath, running along the axes,
    /// closing after four edges. This is what convexity comes to for a path that runs along the axes,
    /// since any such closed shape with more corners than four has one that turns back on itself. A
    /// rectangle covers everything inside its bounds, so rounding its edges to whole pixels can only move
    /// them; a shape that is not one holds members thinner than its bounds, which rounding can swallow.
    /// Computed on the first read and kept, since the path never changes.
    /// </summary>
    public bool IsRectangle
    {
        get
        {
            if (_isRectangle == null)
            {
                _isRectangle = ComputeIsRectangle();
            }

            return _isRectangle.Value;
        }
    }

    /// <summary>
    /// Returns the smallest rectangle containing every point of every segment, including control points
    /// of curve segments. <see cref="PdfRectangle.Empty"/> when the path has no segments. Computed on the
    /// first call and kept, since the path never changes.
    /// </summary>
    public PdfRectangle GetBounds()
    {
        if (_bounds == null)
        {
            _bounds = ComputeBounds();
        }

        return _bounds.Value;
    }

#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    private bool ComputeIsRectangle()
    {
        int subpathCount = 0;
        int edgeCount = 0;
        PdfPoint currentPoint = default;
        PdfPoint subpathStart = default;

        foreach (PdfPathSegment segment in Segments)
        {
            switch (segment.Type)
            {
                case PdfPathSegmentType.MoveTo:
                {
                    subpathCount++;

                    if (subpathCount > 1)
                    {
                        return false;
                    }

                    currentPoint = segment.Points[0];
                    subpathStart = currentPoint;
                    break;
                }
                case PdfPathSegmentType.LineTo:
                {
                    PdfPoint end = segment.Points[0];

                    if (!SegmentIsAxisAligned(currentPoint, end))
                    {
                        return false;
                    }

                    if (!SegmentIsDegenerate(currentPoint, end))
                    {
                        edgeCount++;
                    }

                    if (edgeCount > 4)
                    {
                        return false;
                    }

                    currentPoint = end;
                    break;
                }
                case PdfPathSegmentType.CubicTo:
                {
                    return false;
                }
                case PdfPathSegmentType.Close:
                {
                    if (!SegmentIsAxisAligned(currentPoint, subpathStart))
                    {
                        return false;
                    }

                    if (!SegmentIsDegenerate(currentPoint, subpathStart))
                    {
                        edgeCount++;
                    }

                    currentPoint = subpathStart;
                    break;
                }
            }
        }

        // A subpath left open is closed for filling all the same, so its closing edge counts.
        if (!SegmentIsDegenerate(currentPoint, subpathStart))
        {
            if (!SegmentIsAxisAligned(currentPoint, subpathStart))
            {
                return false;
            }

            edgeCount++;
        }

        return subpathCount == 1 && edgeCount == 4;
    }

#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    private PdfRectangle ComputeBounds()
    {
        var hasPoint = false;
        float minX = 0;
        float minY = 0;
        float maxX = 0;
        float maxY = 0;

        foreach (PdfPathSegment segment in Segments)
        {
            foreach (PdfPoint point in segment.Points)
            {
                if (!hasPoint)
                {
                    minX = point.X;
                    maxX = point.X;
                    minY = point.Y;
                    maxY = point.Y;
                    hasPoint = true;
                    continue;
                }

                minX = Math.Min(minX, point.X);
                minY = Math.Min(minY, point.Y);
                maxX = Math.Max(maxX, point.X);
                maxY = Math.Max(maxY, point.Y);
            }
        }

        return hasPoint ? new PdfRectangle(minX, minY, maxX, maxY) : PdfRectangle.Empty;
    }

    /// <summary>
    /// Returns a new <see cref="PdfPath"/> with every point of every segment transformed by
    /// <paramref name="matrix"/>. This path is unaffected. Returns this same instance, unchanged, when
    /// <paramref name="matrix"/> is <see cref="PdfMatrix.Identity"/>.
    /// </summary>
    public PdfPath Transform(in PdfMatrix matrix)
    {
        if (matrix.IsIdentity)
        {
            return this;
        }

        PdfPathBuilder builder = new();

        foreach (PdfPathSegment segment in Segments)
        {
            switch (segment.Type)
            {
                case PdfPathSegmentType.MoveTo:
                {
                    builder.MoveTo(matrix.MapPoint(segment.Points[0]));
                    break;
                }
                case PdfPathSegmentType.LineTo:
                {
                    builder.LineTo(matrix.MapPoint(segment.Points[0]));
                    break;
                }
                case PdfPathSegmentType.CubicTo:
                {
                    builder.CubicTo(matrix.MapPoint(segment.Points[0]), matrix.MapPoint(segment.Points[1]), matrix.MapPoint(segment.Points[2]));
                    break;
                }
                case PdfPathSegmentType.Close:
                {
                    builder.Close();
                    break;
                }
            }
        }

        return builder.ToPath(FillType);
    }

    // Exact rather than tolerant: a path is classified in its own space, where a tolerance carries no
    // fixed device meaning, and a segment that misses by float noise is better drawn smooth than snapped.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool SegmentIsAxisAligned(in PdfPoint start, in PdfPoint end)
        => start.X == end.X || start.Y == end.Y;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool SegmentIsDegenerate(in PdfPoint start, in PdfPoint end)
        => start.X == end.X && start.Y == end.Y;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static int GetPointCount(PdfPathSegmentType type)
    {
        return type switch
        {
            PdfPathSegmentType.MoveTo => 1,
            PdfPathSegmentType.LineTo => 1,
            PdfPathSegmentType.CubicTo => 3,
            PdfPathSegmentType.Close => 0,
            _ => 0
        };
    }
}
