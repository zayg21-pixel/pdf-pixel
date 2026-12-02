using PdfPixel.Navigation;
using System;
using System.IO;

namespace PdfPixel.Demo.Wpf.ViewModels;

/// <summary>
/// Document to open in a tab: its file name, its bytes or its file, where it comes from and where to scroll to.
/// </summary>
public sealed class DocumentTabRequest
{
    private const long LargeFileLength = 40 * 1024 * 1024;

    public DocumentTabRequest(string fileName, byte[] data, string filePath, PdfDestination destination, DocumentTabRequest parent)
    {
        if (data == null && filePath == null)
        {
            throw new ArgumentException("A request needs the bytes or the path of the file.", nameof(data));
        }

        FileName = fileName ?? throw new ArgumentNullException(nameof(fileName));
        Data = data;
        FilePath = filePath;
        Destination = destination;
        Parent = parent;
    }

    /// <summary>
    /// File name without extension, shown when the document has no title.
    /// </summary>
    public string FileName { get; }

    /// <summary>
    /// Bytes of the PDF file, or null for a large file read from <see cref="FilePath"/>.
    /// </summary>
    public byte[] Data { get; }

    /// <summary>
    /// Path of the file on disk, or null for a file embedded in another document.
    /// </summary>
    public string FilePath { get; }

    /// <summary>
    /// Destination to scroll to once the document is open, or null.
    /// </summary>
    public PdfDestination Destination { get; }

    /// <summary>
    /// Request of the document this one is embedded in, or null when it is not embedded.
    /// </summary>
    public DocumentTabRequest Parent { get; }

    /// <summary>
    /// Reads the file at <paramref name="filePath"/> into a request.
    /// </summary>
    public static DocumentTabRequest FromFile(string filePath) => FromFile(filePath, null);

    /// <summary>
    /// Reads the file at <paramref name="filePath"/> into a request that scrolls to <paramref name="destination"/>; a
    /// large file is read from disk when the document is opened.
    /// </summary>
    public static DocumentTabRequest FromFile(string filePath, PdfDestination destination)
    {
        byte[] data = null;

        if (new FileInfo(filePath).Length < LargeFileLength)
        {
            data = File.ReadAllBytes(filePath);
        }

        return new DocumentTabRequest(Path.GetFileNameWithoutExtension(filePath), data, filePath, destination, null);
    }

    /// <summary>
    /// Copy of this request that scrolls to <paramref name="destination"/>.
    /// </summary>
    public DocumentTabRequest WithDestination(PdfDestination destination) => new(FileName, Data, FilePath, destination, Parent);

    /// <summary>
    /// Opens the PDF file: its bytes, or the file on disk for a large file.
    /// </summary>
    public Stream OpenStream()
    {
        if (Data != null)
        {
            return new MemoryStream(Data);
        }
        else
        {
            return File.OpenRead(FilePath);
        }
    }
}
