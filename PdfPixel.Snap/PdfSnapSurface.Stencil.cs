using Microsoft.Extensions.Logging;
using PdfPixel.Commands;
using PdfPixel.Geometry;
using PdfPixel.Imaging.Decoding;
using PdfPixel.Imaging.Processing;
using PdfPixel.Imaging.Processing.Pipeline;
using PdfPixel.Snap.Imaging;
using PdfPixel.Snap.Painting;
using PdfPixel.Snap.Rasterization;
using System;
using System.Runtime.CompilerServices;

namespace PdfPixel.Snap;

public sealed partial class PdfSnapSurface
{
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    private void PlaceStencil<TSink>(SnapStencil stencil, int left, int top, in PdfIntegerRectangle limits, ref TSink sink)
        where TSink : ISnapCoverageSink
    {
        int firstRow = Math.Max(0, limits.Top - top);
        int endRow = Math.Min(stencil.Height, limits.Bottom - top);

        Span<SnapCoverageRun> placedRuns = Scratch.GetStencilRuns(stencil.Width);
        ReadOnlySpan<int> rowRunStarts = stencil.RowRunStarts;
        ReadOnlySpan<SnapCoverageRun> runs = stencil.Runs;
        ReadOnlySpan<float> values = stencil.Values;

        for (int row = firstRow; row < endRow; row++)
        {
            int runCount = 0;

            foreach (SnapCoverageRun run in runs.Slice(rowRunStarts[row], rowRunStarts[row + 1] - rowRunStarts[row]))
            {
                int runLeft = Math.Max(left + run.Left, limits.Left);
                int runRight = Math.Min(left + run.Left + run.Count, limits.Right);

                if (runRight > runLeft)
                {
                    placedRuns[runCount] = new SnapCoverageRun(runLeft, runRight - runLeft, run.IsFull);
                    runCount++;
                }
            }

            if (runCount > 0)
            {
                SnapCoverageRow coverageRow = new(top + row, left, placedRuns.Slice(0, runCount), values.Slice(row * stencil.Width, stencil.Width));
                sink.AddRow(coverageRow);
            }
        }
    }

    /// <summary>
    /// Returns the stencil mask (ISO 32000-2 8.9.6.2), by the glyph rule in Type 3 glyph content and the image rule
    /// otherwise, or <see langword="null"/> when its samples are not one bit.
    /// </summary>
    private SnapPlacedStencil? CreateImageStencil(IPdfImageDecoder decoder, in SnapImageArea area)
    {
        PdfImageSampleInfo samples = SelectImageSamples(decoder, area).Samples;
        bool paintsOnZero = PdfImageSourceSteps.PaintsOnZero(decoder.Decode);

        if (samples.ComponentCount * samples.BitsPerComponent != 1)
        {
            _logger.LogWarning(
                "A stencil mask of {ComponentCount} components at {BitsPerComponent} bits is skipped; only 1-bit samples are drawn.",
                samples.ComponentCount,
                samples.BitsPerComponent);
            return null;
        }

        PdfImageSourceSteps stencilSteps;

        if (_state.Host.IsType3GlyphContent)
        {
            stencilSteps = PdfImageSourceSteps.ForGlyphStencil(samples, _executionContext.Parameters.Antialias);
        }
        else
        {
            stencilSteps = PdfImageSourceSteps.ForStencil(samples);
        }

        SnapImagePlacement coverage = CreatePlacement(decoder, readsAlpha: false, invertsSamples: paintsOnZero, samples, stencilSteps, area);

        return new SnapPlacedStencil(coverage, area.Footprint, Rasterizer);
    }

    private readonly struct SnapImageStencilGeometry : ISnapGeometry
    {
        private readonly PdfSnapSurface _surface;
        private readonly SnapImageStencil _stencil;

        public SnapImageStencilGeometry(PdfSnapSurface surface, SnapImageStencil stencil, in PdfIntegerRectangle bounds)
        {
            _surface = surface;
            _stencil = stencil;
            Bounds = bounds;
        }

        /// <inheritdoc />
        public PdfIntegerRectangle Bounds { get; }

        /// <inheritdoc />
        public PdfIntegerRectangle? WholePixels => null;

        /// <inheritdoc />
        public void Draw<TPainter>(TPainter painter, in PdfIntegerRectangle limits)
            where TPainter : ISnapRowPainter
        {
            _surface.Draw(new SnapImageStencilSource(_stencil, limits), painter);
        }
    }

    /// <summary>
    /// The coverage of a stencil mask within limits.
    /// </summary>
    private readonly struct SnapImageStencilSource : ISnapCoverageSource
    {
        private readonly SnapImageStencil _stencil;
        private readonly PdfIntegerRectangle _limits;

        public SnapImageStencilSource(SnapImageStencil stencil, in PdfIntegerRectangle limits)
        {
            _stencil = stencil;
            _limits = limits;
        }

        /// <inheritdoc />
        public void Rasterize<TSink>(ref TSink sink)
            where TSink : ISnapCoverageSink
        {
            _stencil.Rasterize(_limits, ref sink);
        }
    }
}
