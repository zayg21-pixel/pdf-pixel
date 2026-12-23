using System;
using System.Numerics;

namespace PdfPixel.Color.Transform;

/// <summary>
/// Represents a function that transforms color vectors in place.
/// </summary>
/// <param name="colors">The color vectors to replace by the transformed ones.</param>
public delegate void PixelProcessorFunction(Span<Vector4> colors);
