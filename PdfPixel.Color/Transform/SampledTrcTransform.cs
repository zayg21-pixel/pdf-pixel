using PdfPixel.Color.Icc;
using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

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
        IccSampledTrc trc0 = _trc0;
        IccSampledTrc trc1 = _trc1;
        IccSampledTrc trc2 = _trc2;
        IccSampledTrc trc3 = _trc3;
        Vector4 lastSamplePosition = _lastSamplePosition;
        ref Vector4 color = ref MemoryMarshal.GetReference(colors);

        switch (_channelCount)
        {
            case 1:
            {
                for (int i = 0; i < colors.Length; i++)
                {
                    color = new Vector4(trc0.Evaluate(color.X), 1f, 1f, 1f);
                    color = ref Unsafe.Add(ref color, 1);
                }

                break;
            }
            case 2:
            {
                for (int i = 0; i < colors.Length; i++)
                {
                    Vector4 position = ColorVectorUtilities.Clamp(color * lastSamplePosition, Vector4.Zero, lastSamplePosition);
                    Vector4 index = ColorVectorUtilities.Truncate(position);
                    ref float red = ref trc0.GetSamplePair(ColorVectorUtilities.ToInt32(position.X));
                    ref float green = ref trc1.GetSamplePair(ColorVectorUtilities.ToInt32(position.Y));
                    Vector4 low = new(red, green, 1f, 1f);
                    Vector4 high = new(Unsafe.Add(ref red, 1), Unsafe.Add(ref green, 1), 1f, 1f);
                    color = low + ((position - index) * (high - low));
                    color = ref Unsafe.Add(ref color, 1);
                }

                break;
            }
            case 3:
            {
                for (int i = 0; i < colors.Length; i++)
                {
                    Vector4 position = ColorVectorUtilities.Clamp(color * lastSamplePosition, Vector4.Zero, lastSamplePosition);
                    Vector4 index = ColorVectorUtilities.Truncate(position);
                    ref float red = ref trc0.GetSamplePair(ColorVectorUtilities.ToInt32(position.X));
                    ref float green = ref trc1.GetSamplePair(ColorVectorUtilities.ToInt32(position.Y));
                    ref float blue = ref trc2.GetSamplePair(ColorVectorUtilities.ToInt32(position.Z));
                    Vector4 low = new(red, green, blue, 1f);
                    Vector4 high = new(Unsafe.Add(ref red, 1), Unsafe.Add(ref green, 1), Unsafe.Add(ref blue, 1), 1f);
                    color = low + ((position - index) * (high - low));
                    color = ref Unsafe.Add(ref color, 1);
                }

                break;
            }
            default:
            {
                for (int i = 0; i < colors.Length; i++)
                {
                    Vector4 position = ColorVectorUtilities.Clamp(color * lastSamplePosition, Vector4.Zero, lastSamplePosition);
                    Vector4 index = ColorVectorUtilities.Truncate(position);
                    ref float red = ref trc0.GetSamplePair(ColorVectorUtilities.ToInt32(position.X));
                    ref float green = ref trc1.GetSamplePair(ColorVectorUtilities.ToInt32(position.Y));
                    ref float blue = ref trc2.GetSamplePair(ColorVectorUtilities.ToInt32(position.Z));
                    ref float alpha = ref trc3.GetSamplePair(ColorVectorUtilities.ToInt32(position.W));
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
