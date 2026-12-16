using PdfPixel.Color;
using PdfPixel.Color.ColorSpace;
using PdfPixel.Color.Transform;
using PdfPixel.Functions;
using PdfPixel.Objects;
using PdfPixel.Rendering;
using PdfPixel.Snap.Painting;
using PdfPixel.Snap.Transparency;
using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Snap.Color;

/// <summary>
/// Converts colors from a source into a target color space, mixing the source's spot colorants into the target's
/// process components when the target does not keep them, applying the transfer function last.
/// </summary>
internal sealed class SnapColorConverter
{
    private const int GrayFunctionIndex = 3;

    private static readonly PdfRange ComplementRange = new(1f, 0f);

    private readonly uint _processByteCount;
    private readonly uint _componentByteCount;
    private readonly int _processComponentCount;
    private readonly int _componentCount;
    private readonly int _sourceProcessComponentCount;
    private readonly PdfColorSampler _sampler;
    private readonly SnapSpotMixer? _spotMixer;
    private readonly IPdfColorTransform? _deviceCmykTransform;
    private readonly PdfColorantComponent[]? _colorantComponents;
    private readonly PdfPalette? _palette;
    private readonly bool _copiesSpotColorants;
    private readonly bool _paintsAllSpotColorants;
    private readonly float _unpaintedProcessValue;

    /// <summary>
    /// Initializes the converter <paramref name="key"/> identifies, mixing the source's spot colorants with
    /// <paramref name="spotMixer"/> when the key mixes them.
    /// </summary>
    public SnapColorConverter(in SnapColorConverterKey key, SnapSpotMixer? spotMixer)
    {
        int targetComponentCount = key.TargetColorSpace.Components;
        _processComponentCount = targetComponentCount;
        _componentCount = targetComponentCount + key.TargetSpotColorants.Count;
        _spotMixer = spotMixer;
        _copiesSpotColorants = key.SourceSpotColorants.Count > 0 && !key.MixesSpotColorants;
        IsIdentity = key.TransferFunction == null
            && spotMixer == null
            && ReferenceEquals(key.SourceColorSpace, key.TargetColorSpace);

        IPdfColorTransform colorTransform = PdfColorTransformFactory.Create(
            key.SourceColorSpace,
            key.SourceDeviceColorMapping,
            key.TargetColorSpace,
            key.TargetDeviceColorMapping,
            key.RenderingIntent,
            key.UseBlackPointCompensation);

        if (key.TransferFunction == null)
        {
            _sampler = new PdfColorSampler([colorTransform]);
        }
        else
        {
            _sampler = new PdfColorSampler(CreateTransferTransforms(colorTransform, key.TransferFunction, key.TargetColorSpace.GetBlendingColorModel()));
        }

        if (IsIdentity)
        {
            _sourceProcessComponentCount = targetComponentCount;
        }
        else
        {
            _sourceProcessComponentCount = _sampler.InputComponentCount;
        }

        SourceComponentCount = _sourceProcessComponentCount + key.SourceSpotColorants.Count;

        _processByteCount = (uint)(targetComponentCount * sizeof(float));
        _componentByteCount = (uint)(_componentCount * sizeof(float));
        _paintsAllSpotColorants = key.SourceColorSpace is PdfSeparationColorSpaceConverter separation
            && separation.Colorants[0].Colorant == PdfColorant.All;
        _unpaintedProcessValue = (key.TargetColorSpace.GetBlendingColorModel() == SnapBlendingColorModel.Cmyk) ? 0f : 1f;

        PdfColorantMapping? mapping = PdfColorTransformFactory.GetColorantMapping(key.SourceColorSpace, key.TargetColorSpace, key.TargetSpotColorants.Colorants);

        if (mapping == null)
        {
            if (!_paintsAllSpotColorants)
            {
                UnpaintedComponents = GetComponentBits(targetComponentCount, _componentCount);
            }
        }
        else
        {
            UnpaintedComponents = GetUnpaintedComponents(mapping, _componentCount);

            if (NamesSpotColorant(mapping, targetComponentCount))
            {
                _colorantComponents = [.. mapping.Components];

                if (key.SourceColorSpace is PdfIndexedColorSpaceConverter indexed)
                {
                    _palette = indexed.Palette;
                }
            }
        }

        if (key.TargetColorSpace is PdfDeviceCmykColorSpaceConverter)
        {
            _deviceCmykTransform = PdfColorTransformFactory.CreateDeviceCmykTransform(key.SourceColorSpace, key.TargetColorSpace);
        }
    }

    /// <summary>
    /// Gets the number of components <see cref="Convert"/> reads: the source's process components, then its spot
    /// colorants.
    /// </summary>
    public int SourceComponentCount { get; }

    /// <summary>
    /// Gets whether <see cref="Convert"/> copies the components unchanged.
    /// </summary>
    public bool IsIdentity { get; }

    /// <summary>
    /// Gets the target components the source colorants do not name, one bit each, from bit 0 (ISO 32000-2, Table 146).
    /// </summary>
    public ulong UnpaintedComponents { get; }

    /// <summary>
    /// Returns the target components the nonzero overprint mode leaves to the backdrop for the source color
    /// <paramref name="components"/> (ISO 32000-2 8.6.7, 11.7.4.3), one bit each from bit 0: those at 0.0 in the
    /// DeviceCMYK color it paints in, when the target is DeviceCMYK or the device CMYK profile; none otherwise.
    /// </summary>
    public ulong GetZeroTintComponents(in ReadOnlySpan<float> components)
    {
        ulong zeroTintComponents = 0;

        if (_deviceCmykTransform != null)
        {
            Span<float> source = stackalloc float[Math.Max(1, _deviceCmykTransform.InputComponentCount)];
            Span<float> deviceCmyk = stackalloc float[_deviceCmykTransform.OutputComponentCount];

            source.Clear();
            components.Slice(0, Math.Min(components.Length, source.Length)).CopyTo(source);
            _deviceCmykTransform.Transform(ref MemoryMarshal.GetReference(source), ref MemoryMarshal.GetReference(deviceCmyk));

            for (int component = 0; component < deviceCmyk.Length; component++)
            {
                if (deviceCmyk[component] == 0)
                {
                    zeroTintComponents |= 1ul << component;
                }
            }
        }

        return zeroTintComponents;
    }

    /// <summary>
    /// Converts the <see cref="SourceComponentCount"/> components at <paramref name="components"/> into
    /// <paramref name="destination"/>.
    /// </summary>
    public void Convert(ref float components, ref float destination)
    {
        if (_spotMixer != null)
        {
            _spotMixer.Mix(ref components, ref destination);
        }
        else if (_colorantComponents != null)
        {
            WriteColorants(_colorantComponents, ref components, ref destination);
        }
        else
        {
            if (IsIdentity)
            {
                Unsafe.CopyBlockUnaligned(ref Unsafe.As<float, byte>(ref destination), ref Unsafe.As<float, byte>(ref components), _processByteCount);
            }
            else
            {
                _sampler.Sample(ref components, ref destination);
            }

            if (_copiesSpotColorants)
            {
                CopySpotColorants(ref components, ref destination);
            }
            else if (_componentCount > _processComponentCount)
            {
                float spotTint = _paintsAllSpotColorants ? components : 0;

                for (int component = _processComponentCount; component < _componentCount; component++)
                {
                    Unsafe.Add(ref destination, component) = spotTint;
                }
            }
        }
    }

    /// <summary>
    /// Converts <paramref name="count"/> colors of <see cref="SourceComponentCount"/> components, starting
    /// <paramref name="sourceStride"/> values apart in <paramref name="source"/>, into consecutive colors of
    /// <paramref name="destination"/>; a color equal to the one before it takes its converted color.
    /// </summary>
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    public void ConvertRow(in ReadOnlySpan<float> source, int sourceStride, in Span<float> destination, int count)
    {
        if (count <= 0)
        {
            return;
        }

        if (IsIdentity && !_copiesSpotColorants && _componentCount == _processComponentCount)
        {
            CopyRow(source, sourceStride, destination, count);
        }
        else
        {
            int sourceComponentCount = SourceComponentCount;
            int componentCount = _componentCount;
            ref float components = ref MemoryMarshal.GetReference(source);
            ref float color = ref MemoryMarshal.GetReference(destination);
            ref float convertedComponents = ref components;
            ref float convertedColor = ref color;

            Convert(ref components, ref color);

            for (int index = 1; index < count; index++)
            {
                components = ref Unsafe.Add(ref components, sourceStride);
                color = ref Unsafe.Add(ref color, componentCount);

                if (SnapComponents.AreEqual(ref components, ref convertedComponents, sourceComponentCount))
                {
                    Unsafe.CopyBlockUnaligned(ref Unsafe.As<float, byte>(ref color), ref Unsafe.As<float, byte>(ref convertedColor), _componentByteCount);
                }
                else
                {
                    Convert(ref components, ref color);
                    convertedComponents = ref components;
                    convertedColor = ref color;
                }
            }
        }
    }

    private void CopyRow(in ReadOnlySpan<float> source, int sourceStride, in Span<float> destination, int count)
    {
        int componentCount = _componentCount;

        if (sourceStride == componentCount)
        {
            source.Slice(0, count * componentCount).CopyTo(destination);
        }
        else
        {
            ref float components = ref MemoryMarshal.GetReference(source);
            ref float color = ref MemoryMarshal.GetReference(destination);

            for (int index = 0; index < count; index++)
            {
                Unsafe.CopyBlockUnaligned(ref Unsafe.As<float, byte>(ref color), ref Unsafe.As<float, byte>(ref components), _processByteCount);
                components = ref Unsafe.Add(ref components, sourceStride);
                color = ref Unsafe.Add(ref color, componentCount);
            }
        }
    }

    private void CopySpotColorants(ref float components, ref float destination)
    {
        ref float sourceSpots = ref Unsafe.Add(ref components, _sourceProcessComponentCount);
        ref float targetSpots = ref Unsafe.Add(ref destination, _processComponentCount);
        var spotByteCount = (uint)((_componentCount - _processComponentCount) * sizeof(float));

        Unsafe.CopyBlockUnaligned(ref Unsafe.As<float, byte>(ref targetSpots), ref Unsafe.As<float, byte>(ref sourceSpots), spotByteCount);
    }

    // TODO: The transfer function is not applied to colorants written directly into spot components.
    private void WriteColorants(PdfColorantComponent[] colorantComponents, ref float components, ref float destination)
    {
        Unsafe.InitBlockUnaligned(ref Unsafe.As<float, byte>(ref destination), 0, _componentByteCount);

        for (int component = 0; component < _processComponentCount; component++)
        {
            Unsafe.Add(ref destination, component) = _unpaintedProcessValue;
        }

        if (_palette == null)
        {
            foreach (PdfColorantComponent colorantComponent in colorantComponents)
            {
                Unsafe.Add(ref destination, colorantComponent.TargetComponent) = Unsafe.Add(ref components, colorantComponent.SourceComponent);
            }
        }
        else
        {
            ReadOnlySpan<float> baseComponents = _palette.GetColor(components).Components.Span;

            foreach (PdfColorantComponent colorantComponent in colorantComponents)
            {
                Unsafe.Add(ref destination, colorantComponent.TargetComponent) = baseComponents[colorantComponent.SourceComponent];
            }
        }
    }

    private static bool NamesSpotColorant(PdfColorantMapping mapping, int processComponentCount)
    {
        var namesSpotColorant = false;

        foreach (PdfColorantComponent colorantComponent in mapping.Components)
        {
            namesSpotColorant |= colorantComponent.TargetComponent >= processComponentCount;
        }

        return namesSpotColorant;
    }

    private static ulong GetUnpaintedComponents(PdfColorantMapping mapping, int componentCount)
    {
        ulong unpaintedComponents = GetComponentBits(0, componentCount);

        foreach (PdfColorantComponent colorantComponent in mapping.Components)
        {
            unpaintedComponents &= ~(1ul << colorantComponent.TargetComponent);
        }

        return unpaintedComponents;
    }

    private static ulong GetComponentBits(int firstComponent, int endComponent)
    {
        ulong bits = 0;

        for (int component = firstComponent; component < endComponent; component++)
        {
            bits |= 1ul << component;
        }

        return bits;
    }

    private static IPdfColorTransform[] CreateTransferTransforms(IPdfColorTransform colorTransform, PdfTransferFunction transferFunction, SnapBlendingColorModel colorModel)
    {
        PdfFunction[] functions = transferFunction.Functions;

        switch (colorModel)
        {
            case SnapBlendingColorModel.Gray:
            {
                PdfTransferFunctionColorTransform grayTransform = new([functions[GrayFunctionIndex]], 1);

                return new IPdfColorTransform[] { colorTransform, grayTransform };
            }
            case SnapBlendingColorModel.Rgb:
            {
                PdfTransferFunctionColorTransform rgbTransform = new(functions, 3);

                return new IPdfColorTransform[] { colorTransform, rgbTransform };
            }
            case SnapBlendingColorModel.Cmyk:
            {
                PdfRange[] complement = [ComplementRange, ComplementRange, ComplementRange, ComplementRange];
                PdfDecodeColorTransform complementTransform = new(complement);
                PdfTransferFunctionColorTransform cmykTransform = new(functions, 4);

                return new IPdfColorTransform[] { colorTransform, complementTransform, cmykTransform, complementTransform };
            }
            default:
            {
                throw new NotSupportedException($"No transfer function applies to the {colorModel} color model.");
            }
        }
    }
}
