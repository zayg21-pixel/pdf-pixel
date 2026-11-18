using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace PdfPixel.PdfPanel.Wpf.Drawing;

/// <summary>
/// Multiplies the visual it is applied to by <see cref="Color"/>, so the paper takes the highlight's color and the
/// content under it stays as dark as it is.
/// </summary>
internal sealed class WpfHighlightEffect : ShaderEffect
{
    private const string ShaderResourceName = "PdfPixel.PdfPanel.Wpf.Drawing.WpfHighlightEffect.ps";

    /// <summary>
    /// Identifies the <see cref="Input"/> dependency property.
    /// </summary>
    public static readonly DependencyProperty InputProperty = RegisterPixelShaderSamplerProperty(nameof(Input), typeof(WpfHighlightEffect), 0);

    /// <summary>
    /// Identifies the <see cref="Color"/> dependency property.
    /// </summary>
    public static readonly DependencyProperty ColorProperty = DependencyProperty.Register(
        nameof(Color),
        typeof(System.Windows.Media.Color),
        typeof(WpfHighlightEffect),
        new UIPropertyMetadata(Colors.Transparent, PixelShaderConstantCallback(0)));

    private static readonly PixelShader Shader = CreateShader();

    public WpfHighlightEffect()
    {
        PixelShader = Shader;
        UpdateShaderValue(InputProperty);
        UpdateShaderValue(ColorProperty);
    }

    /// <summary>
    /// Gets or sets the visual the effect is applied to; the implicit input by default.
    /// </summary>
    public Brush Input
    {
        get => (Brush)GetValue(InputProperty);
        set => SetValue(InputProperty, value);
    }

    /// <summary>
    /// Gets or sets the color the visual is multiplied by, its alpha the strength of the highlight.
    /// </summary>
    public System.Windows.Media.Color Color
    {
        get => (System.Windows.Media.Color)GetValue(ColorProperty);
        set => SetValue(ColorProperty, value);
    }

    private static PixelShader CreateShader()
    {
        Stream? stream = typeof(WpfHighlightEffect).Assembly.GetManifestResourceStream(ShaderResourceName);

        if (stream == null)
        {
            throw new InvalidOperationException($"The pixel shader resource {ShaderResourceName} is missing.");
        }

        PixelShader shader = new();

        using (stream)
        {
            shader.SetStreamSource(stream);
        }

        shader.Freeze();

        return shader;
    }
}
