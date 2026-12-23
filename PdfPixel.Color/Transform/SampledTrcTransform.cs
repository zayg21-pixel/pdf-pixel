using PdfPixel.Color.Icc;
using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
#if !NETSTANDARD2_0
using System.Runtime.Intrinsics;
#endif

namespace PdfPixel.Color.Transform;

/// <summary>
/// Maps each channel through its <see cref="IccSampledTrc"/>.
/// </summary>
internal sealed class SampledTrcTransform : IColorTransform
{
    private readonly int _channelCount;
    private readonly IccSampledTrc _trc0;
    private readonly IccSampledTrc _trc1;
    private readonly IccSampledTrc _trc2;
    private readonly IccSampledTrc _trc3;
    private readonly Vector4 _lastSamplePosition;

    /// <summary>
    /// Initializes a transform from the curve of each channel.
    /// </summary>
    /// <param name="trcs">The curves, at least one. Maximum 4 channels supported.</param>
    public SampledTrcTransform(IccSampledTrc[] trcs)
    {
        _channelCount = trcs.Length;
        _trc0 = trcs[0];
        _trc1 = (_channelCount > 1) ? trcs[1] : _trc0;
        _trc2 = (_channelCount > 2) ? trcs[2] : _trc0;
        _trc3 = (_channelCount > 3) ? trcs[3] : _trc0;
        _lastSamplePosition = new Vector4(
            _trc0.Samples.Length - 1,
            _trc1.Samples.Length - 1,
            _trc2.Samples.Length - 1,
            _trc3.Samples.Length - 1);
    }

    /// <inheritdoc />
    public bool IsIdentity => false;

    /// <inheritdoc />
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    public void Transform(Span<Vector4> colors)
    {
        Vector4 lastSamplePosition = _lastSamplePosition;
        ref Vector4 color = ref MemoryMarshal.GetReference(colors);

        switch (_channelCount)
        {
            case 1:
            {
                IccSampledTrc trc0 = _trc0;

                for (int i = 0; i < colors.Length; i++)
                {
                    color = new Vector4(trc0.Evaluate(color.X), 1f, 1f, 1f);
                    color = ref Unsafe.Add(ref color, 1);
                }

                break;
            }
            case 2:
            {
                ref float samples0 = ref _trc0.FirstSample;
                ref float samples1 = ref _trc1.FirstSample;

                for (int i = 0; i < colors.Length; i++)
                {
                    Vector4 position = ColorVectorUtilities.Clamp(color * lastSamplePosition, Vector4.Zero, lastSamplePosition);
#if NETSTANDARD2_0
                    Vector4 index = ColorVectorUtilities.Truncate(position);
                    ref float red = ref Unsafe.Add(ref samples0, (int)position.X);
                    ref float green = ref Unsafe.Add(ref samples1, (int)position.Y);
#else
                    Vector128<int> indexes = ColorVectorUtilities.ToInt32(position);
                    Vector4 index = Vector128.ConvertToSingle(indexes).AsVector4();
                    ref float red = ref Unsafe.Add(ref samples0, indexes.GetElement(0));
                    ref float green = ref Unsafe.Add(ref samples1, indexes.GetElement(1));
#endif
                    Vector4 low = new(red, green, 1f, 1f);
                    Vector4 high = new(Unsafe.Add(ref red, 1), Unsafe.Add(ref green, 1), 1f, 1f);
                    color = low + ((position - index) * (high - low));
                    color = ref Unsafe.Add(ref color, 1);
                }

                break;
            }
            case 3:
            {
                ref float samples0 = ref _trc0.FirstSample;
                ref float samples1 = ref _trc1.FirstSample;
                ref float samples2 = ref _trc2.FirstSample;

                for (int i = 0; i < colors.Length; i++)
                {
                    Vector4 position = ColorVectorUtilities.Clamp(color * lastSamplePosition, Vector4.Zero, lastSamplePosition);
#if NETSTANDARD2_0
                    Vector4 index = ColorVectorUtilities.Truncate(position);
                    ref float red = ref Unsafe.Add(ref samples0, (int)position.X);
                    ref float green = ref Unsafe.Add(ref samples1, (int)position.Y);
                    ref float blue = ref Unsafe.Add(ref samples2, (int)position.Z);
#else
                    Vector128<int> indexes = ColorVectorUtilities.ToInt32(position);
                    Vector4 index = Vector128.ConvertToSingle(indexes).AsVector4();
                    ref float red = ref Unsafe.Add(ref samples0, indexes.GetElement(0));
                    ref float green = ref Unsafe.Add(ref samples1, indexes.GetElement(1));
                    ref float blue = ref Unsafe.Add(ref samples2, indexes.GetElement(2));
#endif
                    Vector4 low = new(red, green, blue, 1f);
                    Vector4 high = new(Unsafe.Add(ref red, 1), Unsafe.Add(ref green, 1), Unsafe.Add(ref blue, 1), 1f);
                    color = low + ((position - index) * (high - low));
                    color = ref Unsafe.Add(ref color, 1);
                }

                break;
            }
            default:
            {
                ref float samples0 = ref _trc0.FirstSample;
                ref float samples1 = ref _trc1.FirstSample;
                ref float samples2 = ref _trc2.FirstSample;
                ref float samples3 = ref _trc3.FirstSample;

                for (int i = 0; i < colors.Length; i++)
                {
                    Vector4 position = ColorVectorUtilities.Clamp(color * lastSamplePosition, Vector4.Zero, lastSamplePosition);
#if NETSTANDARD2_0
                    Vector4 index = ColorVectorUtilities.Truncate(position);
                    ref float red = ref Unsafe.Add(ref samples0, (int)position.X);
                    ref float green = ref Unsafe.Add(ref samples1, (int)position.Y);
                    ref float blue = ref Unsafe.Add(ref samples2, (int)position.Z);
                    ref float alpha = ref Unsafe.Add(ref samples3, (int)position.W);
#else
                    Vector128<int> indexes = ColorVectorUtilities.ToInt32(position);
                    Vector4 index = Vector128.ConvertToSingle(indexes).AsVector4();
                    ref float red = ref Unsafe.Add(ref samples0, indexes.GetElement(0));
                    ref float green = ref Unsafe.Add(ref samples1, indexes.GetElement(1));
                    ref float blue = ref Unsafe.Add(ref samples2, indexes.GetElement(2));
                    ref float alpha = ref Unsafe.Add(ref samples3, indexes.GetElement(3));
#endif
                    Vector4 low = new(red, green, blue, alpha);
                    Vector4 high = new(Unsafe.Add(ref red, 1), Unsafe.Add(ref green, 1), Unsafe.Add(ref blue, 1), Unsafe.Add(ref alpha, 1));
                    color = low + ((position - index) * (high - low));
                    color = ref Unsafe.Add(ref color, 1);
                }

                break;
            }
        }
    }
}
