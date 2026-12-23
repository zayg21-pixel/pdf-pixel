using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Color.Transform;

/// <summary>
/// Converts the components of colors through a <see cref="ChainedColorTransform"/> of up to four components.
/// </summary>
public sealed class PdfChainedColorTransform : IPdfColorTransform
{
    private const int MaximumComponentCount = 4;

    private readonly ChainedColorTransform _colorTransform;

    /// <summary>
    /// Initializes a transform converting through <paramref name="colorTransform"/>.
    /// </summary>
    /// <param name="colorTransform">Chain the components are converted through.</param>
    /// <param name="inputComponentCount">Number of components the transform reads, 0 to 4.</param>
    /// <param name="outputComponentCount">Number of components the transform produces, 1 to 4.</param>
    public PdfChainedColorTransform(ChainedColorTransform colorTransform, int inputComponentCount, int outputComponentCount)
    {
        if (inputComponentCount < 0 || inputComponentCount > MaximumComponentCount)
        {
            throw new ArgumentOutOfRangeException(nameof(inputComponentCount), "Input component count must be 0 to 4.");
        }

        if (outputComponentCount < 1 || outputComponentCount > MaximumComponentCount)
        {
            throw new ArgumentOutOfRangeException(nameof(outputComponentCount), "Output component count must be 1 to 4.");
        }

        _colorTransform = colorTransform ?? throw new ArgumentNullException(nameof(colorTransform));
        InputComponentCount = inputComponentCount;
        OutputComponentCount = outputComponentCount;
    }

    /// <inheritdoc />
    public int InputComponentCount { get; }

    /// <inheritdoc />
    public int OutputComponentCount { get; }

    /// <inheritdoc />
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    public void Transform(ref float input, int inputStride, ref float output, int outputStride, int count, Span<Vector4> buffer)
    {
        if (count <= 0)
        {
            return;
        }

        Span<Vector4> colors = buffer.Slice(0, count);

        switch (InputComponentCount)
        {
            case 1:
            {
                LoadColors(ref input, inputStride, componentCount: 1, colors);
                break;
            }
            case 3:
            {
                LoadThreeComponentColors(ref input, inputStride, colors);
                break;
            }
            case 4:
            {
                LoadColors(ref input, inputStride, componentCount: 4, colors);
                break;
            }
            default:
            {
                LoadColors(ref input, inputStride, InputComponentCount, colors);
                break;
            }
        }

        _colorTransform.Transform(colors);

        switch (OutputComponentCount)
        {
            case 1:
            {
                StoreColors(colors, ref output, outputStride, componentCount: 1);
                break;
            }
            case 3:
            {
                if (outputStride == 3)
                {
                    StorePackedThreeComponentColors(colors, ref output);
                }
                else
                {
                    StoreColors(colors, ref output, outputStride, componentCount: 3);
                }

                break;
            }
            case 4:
            {
                StoreColors(colors, ref output, outputStride, componentCount: 4);
                break;
            }
            default:
            {
                StoreColors(colors, ref output, outputStride, OutputComponentCount);
                break;
            }
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void LoadColors(ref float input, int inputStride, int componentCount, in Span<Vector4> colors)
    {
        ref Vector4 color = ref MemoryMarshal.GetReference(colors);

        for (int index = 0; index < colors.Length; index++)
        {
            color = ColorVectorUtilities.LoadWithOnePadding(ref input, componentCount);
            color = ref Unsafe.Add(ref color, 1);
            input = ref Unsafe.Add(ref input, inputStride);
        }
    }

    // Every color but the last is followed by another value, so it is read as a whole vector.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void LoadThreeComponentColors(ref float input, int inputStride, in Span<Vector4> colors)
    {
        ref Vector4 color = ref MemoryMarshal.GetReference(colors);

        for (int index = 1; index < colors.Length; index++)
        {
            Vector4 loaded = Unsafe.As<float, Vector4>(ref input);
            loaded.W = 1f;
            color = loaded;
            color = ref Unsafe.Add(ref color, 1);
            input = ref Unsafe.Add(ref input, inputStride);
        }

        color = ColorVectorUtilities.LoadWithOnePadding(ref input, count: 3);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void StoreColors(in Span<Vector4> colors, ref float output, int outputStride, int componentCount)
    {
        ref Vector4 color = ref MemoryMarshal.GetReference(colors);

        for (int index = 0; index < colors.Length; index++)
        {
            ColorVectorUtilities.Store(color, ref output, componentCount);
            color = ref Unsafe.Add(ref color, 1);
            output = ref Unsafe.Add(ref output, outputStride);
        }
    }

    // Every color but the last is written as a whole vector, its fourth value overwritten by the next color.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void StorePackedThreeComponentColors(in Span<Vector4> colors, ref float output)
    {
        ref Vector4 color = ref MemoryMarshal.GetReference(colors);

        for (int index = 1; index < colors.Length; index++)
        {
            Unsafe.As<float, Vector4>(ref output) = color;
            color = ref Unsafe.Add(ref color, 1);
            output = ref Unsafe.Add(ref output, 3);
        }

        ColorVectorUtilities.Store(color, ref output, count: 3);
    }
}
