using PdfPixel.Color.ColorSpace;
using PdfPixel.Color.Icc;

namespace PdfPixel.Gold.Utilities;

/// <summary>
/// Loads the device profiles of the working directory, the mapping a page's own falls back to.
/// </summary>
internal static class ProfileUtilities
{
    /// <summary>
    /// Returns the mapping of the device color spaces to "DeviceGray.icc", "DeviceRGB.icc" and "DeviceCMYK.icc" in the
    /// profiles folder of <paramref name="paths"/>; a missing file leaves its device color space unmapped.
    /// </summary>
    public static PdfDeviceColorMapping LoadWorkingMapping(GoldPaths paths)
    {
        return new PdfDeviceColorMapping(
            LoadProfile(Path.Combine(paths.ProfilesDirectory, "DeviceGray.icc")),
            LoadProfile(Path.Combine(paths.ProfilesDirectory, "DeviceRGB.icc")),
            LoadProfile(Path.Combine(paths.ProfilesDirectory, "DeviceCMYK.icc")));
    }

    private static PdfColorSpaceConverter? LoadProfile(string path)
    {
        if (!File.Exists(path))
        {
            return null;
        }

        return new PdfIccColorSpaceConverter(IccProfile.Parse(File.ReadAllBytes(path)));
    }
}
