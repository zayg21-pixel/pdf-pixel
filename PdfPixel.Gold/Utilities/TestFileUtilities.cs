using PdfPixel.Gold.Manifest;

namespace PdfPixel.Gold.Utilities;

/// <summary>
/// The PDFs of the test files folder, which take part in every run without being registered in "gold.json".
/// </summary>
internal static class TestFileUtilities
{
    /// <summary>
    /// One entry per test file, rendering every page.
    /// </summary>
    public static List<GoldEntry> GetEntries(GoldPaths paths)
    {
        List<GoldEntry> entries = new();

        if (!Directory.Exists(paths.TestFilesDirectory))
        {
            return entries;
        }

        foreach (string testFilePath in Directory.EnumerateFiles(paths.TestFilesDirectory, "*.pdf"))
        {
            GoldEntry entry = new() { Name = Path.GetFileName(testFilePath) };
            entries.Add(entry);
        }

        return entries;
    }

    /// <summary>
    /// Copies the given test files into the source folder, replacing earlier copies.
    /// </summary>
    public static void CopyToSource(GoldPaths paths, List<GoldEntry> testFiles)
    {
        Directory.CreateDirectory(paths.SourceDirectory);

        foreach (GoldEntry testFile in testFiles)
        {
            File.Copy(Path.Combine(paths.TestFilesDirectory, testFile.Name), paths.GetSourcePath(testFile.Name), overwrite: true);
        }
    }
}
