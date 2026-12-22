using PdfPixel.Color.Functions;
using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Color.Icc.Trc;

/// <summary>
/// Factory for creating IIccTrcEvaluator instances for ICC TRC definitions.
/// </summary>
internal static class IccTrcEvaluatorFactory
{
    /// <summary>
    /// Returns an evaluator for the given TRC definition.
    /// </summary>
    /// <param name="trc">TRC definition (gamma, sampled, parametric, or null).</param>
    /// <returns>Evaluator instance for the curve.</returns>
    public static IIccTrcEvaluator Create(IccTrc? trc)
    {
        if (trc == null || trc.Type == IccTrcType.None)
        {
            return IdentityTrcEvaluator.Instance;
        }

        switch (trc.Type)
        {
            case IccTrcType.Gamma:
                return new GammaTrcEvaluator(trc.Gamma);

            case IccTrcType.Sampled:
            {
                if (trc.Samples == null || trc.Samples.Length == 0)
                {
                    return IdentityTrcEvaluator.Instance;
                }

                return new SampledTrcEvaluator(trc.Samples);
            }
            case IccTrcType.Parametric:
                return CreateParametric(trc);

            default:
                return IdentityTrcEvaluator.Instance;
        }
    }

    private static IIccTrcEvaluator CreateParametric(IccTrc trc)
    {
        IccTrcParametricType type = trc.ParametricType;
        IccTrcParameters? p = trc.TrcParameters;

        if (p == null)
        {
            return IdentityTrcEvaluator.Instance;
        }

        switch (type)
        {
            case IccTrcParametricType.Gamma:
                return new GammaTrcEvaluator(p);

            case IccTrcParametricType.PowerWithOffset:
                return new PowerWithOffsetTrcEvaluator(p);

            case IccTrcParametricType.PowerWithOffsetAndC:
                return new PowerWithOffsetAndCTrcEvaluator(p);

            case IccTrcParametricType.PowerWithLinearSegment:
                return new PowerWithLinearSegmentTrcEvaluator(p);

            case IccTrcParametricType.PowerWithLinearSegmentAndOffset:
                return new PowerWithLinearSegmentAndOffsetTrcEvaluator(p);

            default:
                return IdentityTrcEvaluator.Instance;
        }
    }

    private sealed class IdentityTrcEvaluator : IIccTrcEvaluator
    {
        public static readonly IdentityTrcEvaluator Instance = new();

        private IdentityTrcEvaluator()
        {
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float Evaluate(float x) => x;
    }


    private sealed class GammaTrcEvaluator : IIccTrcEvaluator
    {
        private readonly FastPowSeriesDegree3 _pow;

        public GammaTrcEvaluator(float gamma) => _pow = new FastPowSeriesDegree3(gamma);

        public GammaTrcEvaluator(IccTrcParameters parameters) => _pow = new FastPowSeriesDegree3(parameters.Gamma);

#if NETSTANDARD2_0
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
#else
        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
#endif
        public float Evaluate(float x) => _pow.Evaluate(x);
    }

    private sealed class SampledTrcEvaluator : IIccTrcEvaluator
    {
        // The last sample is repeated once, so it reads as a pair too.
        private readonly float[] _samples;
        private readonly float _lastSamplePosition;

        public SampledTrcEvaluator(float[] samples)
        {
            _samples = new float[samples.Length + 1];
            samples.CopyTo(_samples, 0);
            _samples[samples.Length] = samples[samples.Length - 1];
            _lastSamplePosition = samples.Length - 1;
        }

#if NETSTANDARD2_0
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
#else
        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
#endif
        public float Evaluate(float x)
        {
            float position = Math.Max(x * _lastSamplePosition, 0f);
            var index = (int)position;

            if ((uint)index >= (uint)(_samples.Length - 1))
            {
                index = _samples.Length - 2;
            }

            ref float low = ref Unsafe.Add(ref MemoryMarshal.GetReference(_samples.AsSpan()), index);

            return low + ((position - index) * (Unsafe.Add(ref low, 1) - low));
        }
    }

    private sealed class PowerWithLinearSegmentTrcEvaluator : IIccTrcEvaluator
    {
        private readonly FastPowSeriesDegree3 _pow;
        private readonly IccTrcParameters _p;

        public PowerWithLinearSegmentTrcEvaluator(IccTrcParameters p)
        {
            _pow = new FastPowSeriesDegree3(p.Gamma);
            _p = p;
        }

#if NETSTANDARD2_0
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
#else
        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
#endif
        public float Evaluate(float x)
        {
            return (x < _p.Breakpoint)
                ? _p.ConstantC * x
                : _pow.Evaluate((_p.Scale * x) + _p.Offset);
        }
    }

    private sealed class PowerWithLinearSegmentAndOffsetTrcEvaluator : IIccTrcEvaluator
    {
        private readonly FastPowSeriesDegree3 _pow;
        private readonly IccTrcParameters _p;

        public PowerWithLinearSegmentAndOffsetTrcEvaluator(IccTrcParameters p)
        {
            _pow = new FastPowSeriesDegree3(p.Gamma);
            _p = p;
        }

#if NETSTANDARD2_0
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
#else
        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
#endif
        public float Evaluate(float x)
        {
            return (x < _p.Breakpoint)
                ? (_p.ConstantC * x) + _p.LinearOffset
                : _pow.Evaluate((_p.Scale * x) + _p.Offset) + _p.PowerOffset;
        }
    }

    private sealed class PowerWithOffsetAndCTrcEvaluator : IIccTrcEvaluator
    {
        private readonly FastPowSeriesDegree3 _pow;
        private readonly IccTrcParameters _p;

        public PowerWithOffsetAndCTrcEvaluator(IccTrcParameters p)
        {
            _pow = new FastPowSeriesDegree3(p.Gamma);
            _p = p;
        }

#if NETSTANDARD2_0
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
#else
        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
#endif
        public float Evaluate(float x)
        {
            return (x < _p.Breakpoint)
                ? _p.ConstantC
                : _pow.Evaluate((_p.Scale * x) + _p.Offset) + _p.ConstantC;
        }
    }

    private sealed class PowerWithOffsetTrcEvaluator : IIccTrcEvaluator
    {
        private readonly FastPowSeriesDegree3 _pow;
        private readonly IccTrcParameters _p;

        public PowerWithOffsetTrcEvaluator(IccTrcParameters p)
        {
            _pow = new FastPowSeriesDegree3(p.Gamma);
            _p = p;
        }

#if NETSTANDARD2_0
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
#else
        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
#endif
        public float Evaluate(float x)
        {
            return (x < _p.Breakpoint)
                ? 0
                : _pow.Evaluate((_p.Scale * x) + _p.Offset);
        }
    }
}
