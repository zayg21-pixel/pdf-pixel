using PdfPixel.OptionalContent;
using System.Collections.Generic;

namespace PdfPixel.PdfPanel.Layers;

/// <summary>
/// Layers (optional content) shown by the panel: the document's configurations and the one content is rendered with.
/// </summary>
public sealed class PdfPanelLayers
{
    private readonly PdfPanelDocument _panelDocument;

    internal PdfPanelLayers(PdfPanelDocument panelDocument)
    {
        _panelDocument = panelDocument;

        List<PdfUserOptionalContentConfiguration> configurations = [];
        PdfOptionalContentProperties properties = panelDocument.Document.OptionalContentProperties;

        if (properties.DefaultConfiguration != null)
        {
            DefaultSource = properties.DefaultConfiguration;
            configurations.Add(properties.DefaultConfiguration.ToUserConfiguration());
        }

        if (properties.Configurations != null)
        {
            foreach (PdfOptionalContentConfiguration configuration in properties.Configurations)
            {
                configurations.Add(configuration.ToUserConfiguration());
            }
        }

        Configurations = configurations;

        if (configurations.Count > 0)
        {
            Configuration = configurations[0];
        }
    }

    /// <summary>
    /// The document's configurations resolved for the user to switch: the default configuration first,
    /// then the alternate configurations. Empty when the document has no optional content.
    /// </summary>
    public IReadOnlyList<PdfUserOptionalContentConfiguration> Configurations { get; }

    /// <summary>
    /// Configuration content is rendered with; initially the default configuration, or <see langword="null"/>
    /// when the document has no optional content.
    /// </summary>
    public PdfUserOptionalContentConfiguration? Configuration { get; set; }

    /// <summary>
    /// The document's default configuration, or null when the document has no optional content.
    /// </summary>
    internal PdfOptionalContentConfiguration? DefaultSource { get; }

    /// <summary>
    /// Returns the optional content states of <see cref="Configuration"/>, or of the document's default configuration
    /// when there is none.
    /// </summary>
    internal PdfOptionalContentStates GetStates()
    {
        if (Configuration != null)
        {
            return Configuration.ToStates();
        }
        else
        {
            return _panelDocument.Document.OptionalContentProperties.GetDefaultStates();
        }
    }
}
