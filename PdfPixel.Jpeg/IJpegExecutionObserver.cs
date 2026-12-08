namespace PdfPixel.Jpeg;

/// <summary>
/// JPEG work observer, notifies on long-running decoding operation.
/// </summary>
public interface IJpegExecutionObserver
{
    /// <summary>
    /// Notifies that long-running operation chunk is done.
    /// </summary>
    void Notify();
}
