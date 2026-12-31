using PdfPixel.Annotations;
using System;

namespace PdfPixel.Commands;

/// <summary>
/// The recorded appearances of an annotation by visual state, replayed in the state the execution context's
/// <see cref="Execution.PdfCommandExecutionContext.AnnotationStates"/> give the annotation, under its matrix.
/// </summary>
public sealed class DrawAnnotationCommand : PdfCommand
{
    /// <summary>
    /// Initializes the command with the recorded appearance of each visual state of <paramref name="annotation"/>.
    /// </summary>
    /// <param name="annotation">The annotation the appearances are recorded for.</param>
    /// <param name="recordings">The recorded appearances.</param>
    public DrawAnnotationCommand(PdfAnnotation annotation, PdfVisualStateValues<PdfCommandRecorder?> recordings)
    {
        Annotation = annotation ?? throw new ArgumentNullException(nameof(annotation));
        Recordings = recordings ?? throw new ArgumentNullException(nameof(recordings));
    }

    /// <summary>
    /// Gets the annotation the appearances are recorded for.
    /// </summary>
    public PdfAnnotation Annotation { get; }

    /// <summary>
    /// Gets the recorded appearances of the annotation.
    /// </summary>
    public PdfVisualStateValues<PdfCommandRecorder?> Recordings { get; }

    /// <inheritdoc />
    public override PdfCommandKind Kind => PdfCommandKind.DrawAnnotation;

    /// <inheritdoc />
    public override string ToString() => $"{nameof(DrawAnnotationCommand)} {Annotation}";
}
