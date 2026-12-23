using PdfPixel.Color.Icc;
using System.Numerics;
using System.Runtime.CompilerServices;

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
#if NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
#else
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
#endif
    public Vector4 Transform(Vector4 color)
    {
        Vector4 position = Vector4.Max(color * _lastSamplePosition, Vector4.Zero);

        switch (_channelCount)
        {
            case 1:
                return new Vector4(_trc0.Evaluate(color.X), 1f, 1f, 1f);

            case 2:
            {
                Vector4 index = new((int)position.X, (int)position.Y, 0f, 0f);
                ref float red = ref _trc0.GetSamplePair((int)position.X);
                ref float green = ref _trc1.GetSamplePair((int)position.Y);
                Vector4 low = new(red, green, 1f, 1f);
                Vector4 high = new(Unsafe.Add(ref red, 1), Unsafe.Add(ref green, 1), 1f, 1f);
                return low + ((position - index) * (high - low));
            }
            case 3:
            {
                Vector4 index = new((int)position.X, (int)position.Y, (int)position.Z, 0f);
                ref float red = ref _trc0.GetSamplePair((int)position.X);
                ref float green = ref _trc1.GetSamplePair((int)position.Y);
                ref float blue = ref _trc2.GetSamplePair((int)position.Z);
                Vector4 low = new(red, green, blue, 1f);
                Vector4 high = new(Unsafe.Add(ref red, 1), Unsafe.Add(ref green, 1), Unsafe.Add(ref blue, 1), 1f);
                return low + ((position - index) * (high - low));
            }
            default:
            {
                Vector4 index = new((int)position.X, (int)position.Y, (int)position.Z, (int)position.W);
                ref float red = ref _trc0.GetSamplePair((int)position.X);
                ref float green = ref _trc1.GetSamplePair((int)position.Y);
                ref float blue = ref _trc2.GetSamplePair((int)position.Z);
                ref float alpha = ref _trc3.GetSamplePair((int)position.W);
                Vector4 low = new(red, green, blue, alpha);
                Vector4 high = new(Unsafe.Add(ref red, 1), Unsafe.Add(ref green, 1), Unsafe.Add(ref blue, 1), Unsafe.Add(ref alpha, 1));
                return low + ((position - index) * (high - low));
            }
        }
    }
}
