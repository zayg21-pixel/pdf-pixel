using PdfPixel.Geometry;
using PdfPixel.Memory;
using PdfPixel.Shading;
using PdfPixel.Snap.Color;
using PdfPixel.Snap.Painting;
using PdfPixel.Snap.Rasterization;
using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Snap.Shading;

/// <summary>
/// Gives a function-based shading's color at each pixel center inside its domain, evaluated there, or averaged over
/// samples spread across the pixel when the shading is antialiased.
/// </summary>
internal readonly struct SnapFunctionSampler : ISnapShadingSampler
{
    // Offsets of the samples an antialiased pixel averages, from its center along each device axis.
    private static readonly float[] SampleOffsets = [-0.25f, 0.25f];

    private readonly PdfShadingFunction _function;
    private readonly PdfRectangle _domain;
    private readonly PdfMatrix _deviceToDomain;
    private readonly SnapColorConverter _converter;
    private readonly bool _antiAlias;
    private readonly int _componentCount;
    private readonly int _sourceComponentCount;
    private readonly PdfMemoryBlock _components;
    private readonly SnapScratchBuffer _scratch;

    public SnapFunctionSampler(
        PdfShadingFunction function,
        in PdfRectangle domain,
        in PdfMatrix deviceToDomain,
        SnapColorConverter converter,
        bool antiAlias,
        int componentCount,
        in PdfMemoryBlock components,
        SnapScratchBuffer scratch)
    {
        _function = function;
        _domain = domain;
        _deviceToDomain = deviceToDomain;
        _converter = converter;
        _antiAlias = antiAlias;
        _componentCount = componentCount;
        _sourceComponentCount = GetSourceComponentCount(function, converter);
        _components = components;
        _scratch = scratch;
    }

    /// <summary>
    /// Returns how many floats the components buffer of a sampler of rows up to <paramref name="width"/> pixels holds.
    /// </summary>
    public static int GetComponentsLength(PdfShadingFunction function, SnapColorConverter converter, int width)
        => (width + 1) * GetSourceComponentCount(function, converter);

    /// <inheritdoc />
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    public void SampleRow(in SnapCoverageRow row, in SnapColumnSpan columns, in Span<float> colors, in Span<float> shapes)
    {
        int start = row.Start;
        Span<float> buffer = MemoryMarshal.Cast<byte, float>(_components.Span);
        Span<float> sample = buffer.Slice(0, _sourceComponentCount);
        Span<float> runComponents = buffer.Slice(_sourceComponentCount);

        foreach (SnapCoverageRun run in row.Runs)
        {
            int first = Math.Max(run.Left, columns.Left);
            int last = Math.Min(run.Left + run.Count, columns.Right);

            if (first < last)
            {
                SnapRowValues coverage = row.GetCoverage(run);
                ref float pixelCoverage = ref Unsafe.Add(ref MemoryMarshal.GetReference(coverage.Values), (first - run.Left) * coverage.Step);
                int firstIndex = first - start;
                int count = last - first;
                Span<float> components = runComponents.Slice(0, count * _sourceComponentCount);

                components.Clear();

                for (int offset = 0; offset < count; offset++)
                {
                    int index = firstIndex + offset;
                    PdfPoint center = new(start + index + 0.5f, row.Y + 0.5f);
                    PdfPoint domainPoint = _deviceToDomain.MapPoint(center);

                    if (pixelCoverage > 0 && _domain.Contains(domainPoint))
                    {
                        shapes[index] = 1;
                        Evaluate(center, domainPoint, sample, components.Slice(offset * _sourceComponentCount, _sourceComponentCount));
                    }

                    pixelCoverage = ref Unsafe.Add(ref pixelCoverage, coverage.Step);
                }

                Span<float> runColors = colors.Slice(firstIndex * _componentCount, count * _componentCount);
                _converter.ConvertRow(components, _sourceComponentCount, runColors, count, _scratch.GetColorConversion(_converter.GetBufferLength(count)));
            }
        }
    }

    private static int GetSourceComponentCount(PdfShadingFunction function, SnapColorConverter converter)
        => Math.Max(1, Math.Max(function.ComponentCount, converter.SourceComponentCount));

    /// <summary>
    /// Writes the color of the pixel centered on <paramref name="center"/>, which maps to
    /// <paramref name="domainPoint"/>: the function there, or the average of the samples spread across the pixel, each
    /// held to the domain, when the shading is antialiased.
    /// </summary>
    private void Evaluate(in PdfPoint center, in PdfPoint domainPoint, in Span<float> sample, in Span<float> destination)
    {
        if (_antiAlias)
        {
            float weight = 1f / (SampleOffsets.Length * SampleOffsets.Length);

            foreach (float rowOffset in SampleOffsets)
            {
                foreach (float columnOffset in SampleOffsets)
                {
                    PdfPoint samplePoint = _deviceToDomain.MapPoint(new PdfPoint(center.X + columnOffset, center.Y + rowOffset));
                    float x = Math.Max(_domain.Left, Math.Min(_domain.Right, samplePoint.X));
                    float y = Math.Max(_domain.Top, Math.Min(_domain.Bottom, samplePoint.Y));
                    PdfPoint input = new(x, y);
                    _function.Evaluate(ref Unsafe.As<PdfPoint, float>(ref input), ref MemoryMarshal.GetReference(sample));

                    for (int component = 0; component < destination.Length; component++)
                    {
                        destination[component] += sample[component] * weight;
                    }
                }
            }
        }
        else
        {
            PdfPoint input = domainPoint;
            _function.Evaluate(ref Unsafe.As<PdfPoint, float>(ref input), ref MemoryMarshal.GetReference(destination));
        }
    }
}
