using PdfPixel.Geometry;
using PdfPixel.Objects;
using PdfPixel.Parsing;

namespace PdfPixel.Annotations;

/// <summary>
/// How the icons of a push button are placed in it (IF dictionary).
/// </summary>
public sealed class PdfIconFit
{
    private static readonly PdfPoint CenterPosition = new(0.5f, 0.5f);

    private PdfIconFit(PdfDictionary? dictionary)
    {
        Position = CenterPosition;

        if (dictionary == null)
        {
            return;
        }

        ScaleCondition = dictionary.GetNameOrDefault(PdfTokens.SWKey).AsEnum<PdfIconScaleCondition>();
        ScaleType = dictionary.GetNameOrDefault(PdfTokens.IconScaleTypeKey).AsEnum<PdfIconScaleType>();
        IgnoreBorder = dictionary.GetBooleanOrDefault(PdfTokens.FBKey);

        PdfArray? position = dictionary.GetArray(PdfTokens.IconPositionKey);
        if (position != null && position.Count >= 2)
        {
            Position = new PdfPoint(position.GetFloatOrDefault(0), position.GetFloatOrDefault(1));
        }
    }

    /// <summary>
    /// Gets when the icon is scaled (/SW).
    /// </summary>
    public PdfIconScaleCondition ScaleCondition { get; }

    /// <summary>
    /// Gets how the icon is scaled (/S).
    /// </summary>
    public PdfIconScaleType ScaleType { get; }

    /// <summary>
    /// Gets the fractions of the leftover space at the left of the icon and below it (/A).
    /// </summary>
    public PdfPoint Position { get; }

    /// <summary>
    /// Gets whether the button is filled up to its edges, over the border (/FB).
    /// </summary>
    public bool IgnoreBorder { get; }

    /// <summary>
    /// The icon fit of <paramref name="dictionary"/>, or the default one when it is absent.
    /// </summary>
    internal static PdfIconFit FromDictionary(PdfDictionary? dictionary) => new(dictionary);
}
