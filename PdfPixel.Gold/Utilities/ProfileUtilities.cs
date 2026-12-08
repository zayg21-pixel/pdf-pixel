using PdfPixel.Color;
using PdfPixel.Color.ColorSpace;
using PdfPixel.Color.Icc;

namespace PdfPixel.Gold.Utilities;

/// <summary>
/// Loads the device profiles of the working directory and gives each page the ones its PDF does not define.
/// </summary>
internal static class ProfileUtilities
{
    /// <summary>
    /// Loads "DeviceGray.icc", "DeviceRGB.icc" and "DeviceCMYK.icc" from the profiles folder of
    /// <paramref name="paths"/>; a missing file keeps the built-in profile for its component count.
    /// </summary>
    public static PdfDeviceProfiles LoadDeviceProfiles(GoldPaths paths)
    {
        return new PdfDeviceProfiles(
            LoadProfile(Path.Combine(paths.ProfilesDirectory, "DeviceGray.icc")),
            LoadProfile(Path.Combine(paths.ProfilesDirectory, "DeviceRGB.icc")),
            LoadProfile(Path.Combine(paths.ProfilesDirectory, "DeviceCMYK.icc")));
    }

    /// <summary>
    /// Returns the device profiles a page with <paramref name="pageProfiles"/> renders with: each profile its PDF
    /// defines, <paramref name="workingProfiles"/>' where it defines none.
    /// </summary>
    public static PdfDeviceProfiles GetPageDeviceProfiles(PdfDeviceProfiles pageProfiles, PdfDeviceProfiles workingProfiles)
    {
        PdfDeviceProfiles deviceProfiles = pageProfiles;

        if (!workingProfiles.IsDefault)
        {
            PdfDeviceProfiles builtInProfiles = PdfDeviceProfiles.Default;

            deviceProfiles = new PdfDeviceProfiles(
                SelectProfile(pageProfiles.Gray, workingProfiles.Gray, builtInProfiles.Gray),
                SelectProfile(pageProfiles.Rgb, workingProfiles.Rgb, builtInProfiles.Rgb),
                SelectProfile(pageProfiles.Cmyk, workingProfiles.Cmyk, builtInProfiles.Cmyk));
        }

        return deviceProfiles;
    }

    private static PdfColorSpaceConverter? LoadProfile(string path)
    {
        if (!File.Exists(path))
        {
            return null;
        }

        return new PdfIccColorSpaceConverter(IccProfile.Parse(File.ReadAllBytes(path)));
    }

    /// <summary>
    /// Returns the PDF's profile, the working one where the PDF has the built-in one, and <see langword="null"/> for the
    /// built-in one where neither defines it.
    /// </summary>
    private static PdfColorSpaceConverter? SelectProfile(PdfColorSpaceConverter pageProfile, PdfColorSpaceConverter workingProfile, PdfColorSpaceConverter builtInProfile)
    {
        PdfColorSpaceConverter? profile = null;

        if (!ReferenceEquals(pageProfile, builtInProfile))
        {
            profile = pageProfile;
        }
        else if (!ReferenceEquals(workingProfile, builtInProfile))
        {
            profile = workingProfile;
        }

        return profile;
    }
}
