using PdfPixel.Functions;
using PdfPixel.Objects;
using PdfPixel.Parsing;
using System;

namespace PdfPixel.Rendering;

/// <summary>
/// A transfer function (TR): one function each for red, green, blue and gray, or their complements cyan,
/// magenta, yellow and black.
/// </summary>
public sealed class PdfTransferFunction
{
    private const int FunctionCount = 4;
    private const int GrayFunctionIndex = 3;
    private const int GrayComponentCount = 1;
    private const int RgbComponentCount = 3;
    private const int CmykComponentCount = 4;

    private readonly PdfFunction[] _functions;

    private PdfTransferFunction(PdfFunction[] functions)
    {
        _functions = functions;
        IsIdentity = true;

        foreach (PdfFunction function in functions)
        {
            IsIdentity &= function is IdentityPdfFunction;
        }
    }

    /// <summary>
    /// Gets whether every component keeps its value.
    /// </summary>
    public bool IsIdentity { get; }

    /// <summary>
    /// Returns the additive gray <paramref name="value"/> through the gray function; a function giving no output
    /// keeps the value.
    /// </summary>
    public float TransferGray(float value) => TransferAdditive(GrayFunctionIndex, value);

    /// <summary>
    /// Returns <paramref name="value"/> of <paramref name="component"/> in a device color of
    /// <paramref name="processComponentCount"/> process components followed by spot components, through the function
    /// of that component (ISO 32000-2 10.5): gray for a gray device, red, green and blue for an RGB device, cyan,
    /// magenta, yellow and black for a CMYK device, gray for a spot component (10.6.5). Subtractive components pass
    /// through in additive form. A function giving no output keeps the value.
    /// </summary>
    /// <param name="processComponentCount">Number of process components of the device: 1, 3 or 4.</param>
    /// <param name="component">Index of the component, spot components after the process ones.</param>
    /// <param name="value">Value of the component.</param>
    public float Transfer(int processComponentCount, int component, float value)
    {
        float transferred;

        if (component >= processComponentCount)
        {
            transferred = TransferSubtractive(GrayFunctionIndex, value);
        }
        else
        {
            switch (processComponentCount)
            {
                case GrayComponentCount:
                {
                    transferred = TransferAdditive(GrayFunctionIndex, value);
                    break;
                }
                case RgbComponentCount:
                {
                    transferred = TransferAdditive(component, value);
                    break;
                }
                case CmykComponentCount:
                {
                    transferred = TransferSubtractive(component, value);
                    break;
                }
                default:
                {
                    throw new ArgumentOutOfRangeException(nameof(processComponentCount), "A device has 1, 3 or 4 process components.");
                }
            }
        }

        return transferred;
    }

    /// <summary>
    /// Returns the transfer function held by <paramref name="key"/> of <paramref name="dictionary"/>: a single
    /// function, which applies to every component, an array of four functions, or the name Identity, each function of
    /// the array also the name Identity.
    /// </summary>
    /// <param name="dictionary">Dictionary holding the TR entry.</param>
    /// <param name="key">Key of the TR entry.</param>
    /// <returns>The transfer function, or null for absent or invalid input.</returns>
    internal static PdfTransferFunction? GetTransferFunction(PdfDictionary dictionary, in PdfString key)
        => dictionary.Document.ObjectCache.GetOrCreate(dictionary, key, FromObject);

    /// <summary>
    /// Returns the transfer function held by the TR2 entry of <paramref name="dictionary"/>: a value TR takes, or the
    /// name Default, the transfer function in effect at the start of the page, which is the identity.
    /// </summary>
    /// <param name="dictionary">Dictionary holding the TR2 entry.</param>
    /// <returns>The transfer function, or null for absent or invalid input.</returns>
    internal static PdfTransferFunction? GetTransferFunction2(PdfDictionary dictionary)
        => dictionary.Document.ObjectCache.GetOrCreate(dictionary, PdfTokens.TransferFunction2Key, FromObjectOrDefault);

    private static PdfTransferFunction? FromObjectOrDefault(PdfObject functionObject)
    {
        if (functionObject.Value.AsName() == PdfTokens.DefaultValue)
        {
            return CreateIdentity();
        }
        else
        {
            return FromObject(functionObject);
        }
    }

    private static PdfTransferFunction? FromObject(PdfObject functionObject)
    {
        PdfValue value = functionObject.Value;

        if (value is PdfArrayValue)
        {
            return FromArray(value.AsArray());
        }
        else if (IsIdentityName(value.AsName()))
        {
            return CreateIdentity();
        }
        else
        {
            return FromFunction(PdfFunctions.FromObject(functionObject));
        }
    }

    private static PdfTransferFunction CreateIdentity()
    {
        IdentityPdfFunction identity = new();

        return new PdfTransferFunction([identity, identity, identity, identity]);
    }

    private static bool IsIdentityName(PdfString? name) => name == PdfTokens.IdentityKey;

    private static PdfTransferFunction? FromArray(PdfArray? array)
    {
        if (array == null || array.Count != FunctionCount)
        {
            return null;
        }

        var functions = new PdfFunction[FunctionCount];

        for (int index = 0; index < FunctionCount; index++)
        {
            PdfFunction? function;

            if (IsIdentityName(array.GetName(index)))
            {
                function = new IdentityPdfFunction();
            }
            else
            {
                function = PdfFunctions.GetFunction(array, index);
            }

            if (function == null)
            {
                return null;
            }

            functions[index] = function;
        }

        return new PdfTransferFunction(functions);
    }

    private static PdfTransferFunction? FromFunction(PdfFunction? function)
    {
        if (function == null)
        {
            return null;
        }

        return new PdfTransferFunction([function, function, function, function]);
    }

    private float TransferAdditive(int functionIndex, float value)
    {
        ReadOnlySpan<float> result = _functions[functionIndex].Evaluate(value);
        float transferred = value;

        if (!result.IsEmpty)
        {
            transferred = result[0];
        }

        return transferred;
    }

    private float TransferSubtractive(int functionIndex, float value) => 1f - TransferAdditive(functionIndex, 1f - value);
}
