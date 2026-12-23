using PdfPixel.Color;
using PdfPixel.Color.ColorSpace;
using PdfPixel.Color.Transform;
using PdfPixel.Rendering;
using PdfPixel.Snap.Painting;
using PdfPixel.Snap.Transparency;
using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Snap.Color;

/// <summary>
/// Converts colors from a source into a target color space, mixing the source's spot colorants into the target's
/// process components when the target does not keep them, applying the transfer function last.
/// </summary>
internal sealed class SnapColorConverter
{
    private readonly uint _processByteCount;
    private readonly uint _componentByteCount;
    private readonly int _processComponentCount;
    private readonly int _componentCount;
    private readonly int _sourceProcessComponentCount;
    private readonly IPdfColorTransform _colorTransform;
    private readonly SnapSpotMixer? _spotMixer;
    private readonly IPdfColorTransform? _deviceCmykTransform;
    private readonly PdfColorantComponent[]? _colorantComponents;
    private readonly PdfPalette? _palette;
    private readonly PdfTransferFunction? _transferFunction;
    private readonly bool _copiesSpotColorants;
    private readonly bool _paintsAllSpotColorants;
    private readonly float _unpaintedProcessValue;

    public SnapColorConverter(in SnapColorConverterKey key, SnapSpotMixer? spotMixer)
    {
        int targetComponentCount = key.TargetColorSpace.Components;
        _processComponentCount = targetComponentCount;
        _componentCount = targetComponentCount + key.TargetSpotColorants.Count;
        _spotMixer = spotMixer;
        _transferFunction = key.TransferFunction;
        _copiesSpotColorants = key.SourceSpotColorants.Count > 0 && !key.MixesSpotColorants;
        IsIdentity = key.TransferFunction == null
            && spotMixer == null
            && ReferenceEquals(key.SourceColorSpace, key.TargetColorSpace);

        _colorTransform = PdfColorTransformFactory.Create(
            key.SourceColorSpace,
            key.SourceDeviceColorMapping,
            key.TargetColorSpace,
            key.TargetDeviceColorMapping,
            key.RenderingIntent,
            key.UseBlackPointCompensation);

        if (IsIdentity)
        {
            _sourceProcessComponentCount = targetComponentCount;
        }
        else
        {
            _sourceProcessComponentCount = _colorTransform.InputComponentCount;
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
    /// Gets the number of components <see cref="ConvertRow"/> reads for each color: the source's process components, then its spot
    /// colorants.
    /// </summary>
    public int SourceComponentCount { get; }

    /// <summary>
    /// Gets whether <see cref="ConvertRow"/> copies the components unchanged.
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
            _deviceCmykTransform.Transform(source, deviceCmyk);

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
    /// Returns the number of bytes the conversion of <paramref name="count"/> colors works in.
    /// </summary>
    public int GetBufferLength(int count)
    {
        int length = count * (Unsafe.SizeOf<Vector4>() + sizeof(int) + (SourceComponentCount * sizeof(float)));

        if (_spotMixer != null)
        {
            length += _spotMixer.GetBufferLength(count);
        }

        return length;
    }

    /// <summary>
    /// Converts a single color into <paramref name="destination"/>, the components <paramref name="components"/> lacks
    /// taken as 0.
    /// </summary>
    public void ConvertColor(in ReadOnlySpan<float> components, in Span<float> destination, SnapScratchBuffer scratch)
    {
        Span<float> source = stackalloc float[Math.Max(1, SourceComponentCount)];

        source.Clear();
        components.Slice(0, Math.Min(components.Length, SourceComponentCount)).CopyTo(source);
        ConvertRow(source, source.Length, destination, count: 1, scratch.GetColorConversion(GetBufferLength(1)));
    }

    /// <summary>
    /// Converts <paramref name="count"/> colors of <see cref="SourceComponentCount"/> components, starting
    /// <paramref name="sourceStride"/> values apart in <paramref name="source"/>, into consecutive colors of
    /// <paramref name="destination"/>; a run of equal colors is converted once. <paramref name="buffer"/> is the
    /// <see cref="GetBufferLength"/> bytes the conversion works in.
    /// </summary>
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    public void ConvertRow(in ReadOnlySpan<float> source, int sourceStride, in Span<float> destination, int count, in Span<byte> buffer)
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
            var sourceByteCount = (uint)(sourceComponentCount * sizeof(float));
            int vectorsLength = count * Unsafe.SizeOf<Vector4>();
            int runStartsLength = count * sizeof(int);
            int runColorsLength = count * sourceComponentCount * sizeof(float);
            Span<Vector4> vectors = MemoryMarshal.Cast<byte, Vector4>(buffer.Slice(0, vectorsLength));
            Span<int> runStarts = MemoryMarshal.Cast<byte, int>(buffer.Slice(vectorsLength, runStartsLength));
            Span<float> runColors = MemoryMarshal.Cast<byte, float>(buffer.Slice(vectorsLength + runStartsLength, runColorsLength));
            Span<byte> mixerBuffer = buffer.Slice(vectorsLength + runStartsLength + runColorsLength);
            ref float components = ref MemoryMarshal.GetReference(source);
            ref float runColor = ref MemoryMarshal.GetReference(runColors);
            ref float nextRunColor = ref runColor;
            ref int runStart = ref MemoryMarshal.GetReference(runStarts);
            int runCount = 0;

            for (int index = 0; index < count; index++)
            {
                if (runCount == 0 || !SnapComponents.AreEqual(ref components, ref runColor, sourceComponentCount))
                {
                    runColor = ref nextRunColor;
                    Unsafe.CopyBlockUnaligned(ref Unsafe.As<float, byte>(ref runColor), ref Unsafe.As<float, byte>(ref components), sourceByteCount);
                    runStart = index;
                    nextRunColor = ref Unsafe.Add(ref nextRunColor, sourceComponentCount);
                    runStart = ref Unsafe.Add(ref runStart, 1);
                    runCount++;
                }

                components = ref Unsafe.Add(ref components, sourceStride);
            }

            ConvertColors(runColors, destination, runCount, vectors, mixerBuffer);

            if (runCount < count)
            {
                SpreadRuns(ref MemoryMarshal.GetReference(destination), runStarts.Slice(0, runCount), count);
            }
        }
    }

    /// <summary>
    /// Converts <paramref name="count"/> consecutive colors.
    /// </summary>
    private void ConvertColors(in ReadOnlySpan<float> sourceColors, in Span<float> destinationColors, int count, in Span<Vector4> vectors, in Span<byte> mixerBuffer)
    {
        int sourceComponentCount = SourceComponentCount;
        int componentCount = _componentCount;
        ref float source = ref MemoryMarshal.GetReference(sourceColors);
        ref float destination = ref MemoryMarshal.GetReference(destinationColors);

        if (_spotMixer != null)
        {
            _spotMixer.Mix(sourceColors, sourceComponentCount, destinationColors, count, mixerBuffer);
        }
        else if (_colorantComponents != null)
        {
            ref float components = ref source;
            ref float color = ref destination;

            for (int index = 0; index < count; index++)
            {
                WriteColorants(_colorantComponents, ref components, ref color);
                components = ref Unsafe.Add(ref components, sourceComponentCount);
                color = ref Unsafe.Add(ref color, componentCount);
            }
        }
        else
        {
            if (IsIdentity)
            {
                ref float components = ref source;
                ref float color = ref destination;

                for (int index = 0; index < count; index++)
                {
                    Unsafe.CopyBlockUnaligned(ref Unsafe.As<float, byte>(ref color), ref Unsafe.As<float, byte>(ref components), _processByteCount);
                    components = ref Unsafe.Add(ref components, sourceComponentCount);
                    color = ref Unsafe.Add(ref color, componentCount);
                }
            }
            else
            {
                _colorTransform.Transform(ref source, sourceComponentCount, ref destination, componentCount, count, vectors);
            }

            if (componentCount > _processComponentCount)
            {
                WriteSpotColorants(ref source, ref destination, count);
            }
        }

        if (_transferFunction != null)
        {
            ref float color = ref destination;

            for (int index = 0; index < count; index++)
            {
                ApplyTransferFunction(_transferFunction, ref color);
                color = ref Unsafe.Add(ref color, componentCount);
            }
        }
    }

    /// <summary>
    /// Copies the first of the <paramref name="count"/> colors at <paramref name="destination"/>, one for each of
    /// <paramref name="runStarts"/>, over their runs, the last one first, as a run never starts before its color.
    /// </summary>
    private void SpreadRuns(ref float destination, in ReadOnlySpan<int> runStarts, int count)
    {
        int componentCount = _componentCount;
        int lastRun = runStarts.Length - 1;
        int runEnd = count;
        ref int runStart = ref Unsafe.Add(ref MemoryMarshal.GetReference(runStarts), lastRun);
        ref float runColor = ref Unsafe.Add(ref destination, lastRun * componentCount);
        ref float color = ref Unsafe.Add(ref destination, (count - 1) * componentCount);

        for (int run = lastRun; run >= 0; run--)
        {
            for (int index = runEnd - 1; index >= runStart; index--)
            {
                Unsafe.CopyBlockUnaligned(ref Unsafe.As<float, byte>(ref color), ref Unsafe.As<float, byte>(ref runColor), _componentByteCount);
                color = ref Unsafe.Subtract(ref color, componentCount);
            }

            runEnd = runStart;
            runStart = ref Unsafe.Subtract(ref runStart, 1);
            runColor = ref Unsafe.Subtract(ref runColor, componentCount);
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

    private void WriteSpotColorants(ref float source, ref float destination, int count)
    {
        int sourceComponentCount = SourceComponentCount;
        int componentCount = _componentCount;
        int spotCount = componentCount - _processComponentCount;
        var spotByteCount = (uint)(spotCount * sizeof(float));

        ref float components = ref source;
        ref float targetSpots = ref Unsafe.Add(ref destination, _processComponentCount);

        for (int index = 0; index < count; index++)
        {
            if (_copiesSpotColorants)
            {
                ref float sourceSpots = ref Unsafe.Add(ref components, _sourceProcessComponentCount);
                Unsafe.CopyBlockUnaligned(ref Unsafe.As<float, byte>(ref targetSpots), ref Unsafe.As<float, byte>(ref sourceSpots), spotByteCount);
            }
            else
            {
                float spotTint = _paintsAllSpotColorants ? components : 0;

                for (int spot = 0; spot < spotCount; spot++)
                {
                    Unsafe.Add(ref targetSpots, spot) = spotTint;
                }
            }

            components = ref Unsafe.Add(ref components, sourceComponentCount);
            targetSpots = ref Unsafe.Add(ref targetSpots, componentCount);
        }
    }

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

    private void ApplyTransferFunction(PdfTransferFunction transferFunction, ref float destination)
    {
        for (int component = 0; component < _componentCount; component++)
        {
            bool isUnpaintedSpot = component >= _processComponentCount && (UnpaintedComponents & (1ul << component)) != 0;

            if (!isUnpaintedSpot)
            {
                ref float value = ref Unsafe.Add(ref destination, component);
                value = transferFunction.Transfer(_processComponentCount, component, value);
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
}
