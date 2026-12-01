using BenchmarkDotNet.Attributes;
using PdfPixel.Memory;
using System;

namespace Benchmarks
{
    [MemoryDiagnoser]
    public class PdfMemoryPoolBenchmark
    {
        private const int HalfSegmentLength = PdfMemoryPool.DefaultSegmentLength / 2;

        private static readonly int[] RentLengths = [256, 1000, 4096, 300, 65536, 2048, 512, 16384, 700, 8192, 256, 32768, 1500, 4000, 128, 131072];

        private readonly PdfMemoryBlock[] _rented = new PdfMemoryBlock[RentLengths.Length];
        private PdfMemoryBlock[] _held = [];
        private PdfMemoryPool _pool;

        /// <summary>
        /// Gets or sets the number of segments in the pool, each half rented.
        /// </summary>
        [Params(1, 20, 80)]
        public int SegmentCount { get; set; }

        [GlobalSetup]
        public void Setup()
        {
            TimeSpan trimDelay = TimeSpan.FromHours(1);
            PdfMemoryPool pool = new(
                PdfMemoryPool.DefaultCategoryCount,
                PdfMemoryPool.DefaultSegmentLength,
                PdfMemoryPool.DefaultSmallestBlockLength,
                PdfMemoryPool.DefaultMinimumTrimCapacity,
                PdfMemoryPool.DefaultTrimStepRatio,
                in trimDelay);
            PdfMemoryBlock[] halves = new PdfMemoryBlock[SegmentCount * 2];

            for (int index = 0; index < halves.Length; index++)
            {
                halves[index] = pool.Rent(HalfSegmentLength);
            }

            _held = new PdfMemoryBlock[SegmentCount];

            for (int index = 0; index < SegmentCount; index++)
            {
                halves[index * 2].Dispose();
                _held[index] = halves[(index * 2) + 1];
            }

            _pool = pool;
        }

        [GlobalCleanup]
        public void Cleanup()
        {
            foreach (PdfMemoryBlock block in _held)
            {
                block.Dispose();
            }

            _pool.Dispose();
        }

        [Benchmark(OperationsPerInvoke = 16)]
        public void RentAndReturn()
        {
            for (int index = 0; index < RentLengths.Length; index++)
            {
                _rented[index] = _pool.Rent(RentLengths[index]);
            }

            for (int index = RentLengths.Length - 1; index >= 0; index--)
            {
                _rented[index].Dispose();
            }
        }
    }
}
