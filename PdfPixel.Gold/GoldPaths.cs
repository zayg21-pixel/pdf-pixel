namespace PdfPixel.Gold;

/// <summary>
/// Locations inside the working directory: "gold.json" at its root, and the test files, the source PDFs,
/// their golden snapshots, the inspect folder and the device profiles in fixed subfolders.
/// </summary>
internal sealed class GoldPaths
{
    public GoldPaths(string workingDirectory)
    {
        WorkingDirectory = Path.GetFullPath(workingDirectory);
        ManifestPath = Path.Combine(WorkingDirectory, "gold.json");
        TestFilesDirectory = Path.Combine(WorkingDirectory, "TestFiles");
        SourceDirectory = Path.Combine(WorkingDirectory, "Source");
        SnapshotsDirectory = Path.Combine(WorkingDirectory, "Snapshots");
        InspectDirectory = Path.Combine(WorkingDirectory, "Inspect");
        ProfilesDirectory = Path.Combine(WorkingDirectory, "Profiles");
    }

    /// <summary>
    /// The working directory given on the command line, as a full path.
    /// </summary>
    public string WorkingDirectory { get; }

    /// <summary>
    /// The "gold.json" manifest.
    /// </summary>
    public string ManifestPath { get; }

    /// <summary>
    /// Folder of the PDFs that belong to the corpus without being registered in the manifest.
    /// </summary>
    public string TestFilesDirectory { get; }

    /// <summary>
    /// Folder the registered PDFs are downloaded into and the test files are copied into.
    /// </summary>
    public string SourceDirectory { get; }

    /// <summary>
    /// Folder holding one subfolder of golden snapshots per PDF.
    /// </summary>
    public string SnapshotsDirectory { get; }

    /// <summary>
    /// Folder a comparison collects its differing pages into.
    /// </summary>
    public string InspectDirectory { get; }

    /// <summary>
    /// Folder of the device profiles every page renders with where its PDF defines none: "DeviceGray.icc",
    /// "DeviceRGB.icc" and "DeviceCMYK.icc", each optional.
    /// </summary>
    public string ProfilesDirectory { get; }

    /// <summary>
    /// Path of the source PDF with the given file name.
    /// </summary>
    public string GetSourcePath(string pdfName) => Path.Combine(SourceDirectory, pdfName);

    /// <summary>
    /// Folder of the golden snapshots of the PDF with the given file name.
    /// </summary>
    public string GetSnapshotDirectory(string pdfName) => Path.Combine(SnapshotsDirectory, Path.GetFileNameWithoutExtension(pdfName));
}
