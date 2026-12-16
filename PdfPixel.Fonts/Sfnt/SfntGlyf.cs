using PdfPixel.Geometry;

namespace PdfPixel.Fonts.Sfnt;

/// <summary>
/// Represents an evaluated SFNT "glyf" table: a lazily-populated, GID-indexed cache of glyph paths.
/// A path is emitted on demand (see <see cref="SfntGlyfProcessor.ResolvePath"/>) and cached here
/// afterward, a glyph without outline (e.g. space) as an empty path.
/// Repacking does not read this cache: it walks every glyph exactly once and keeps none of them.
/// </summary>
public class SfntGlyf
{
    private PdfPath?[]? _paths;

    /// <summary>
    /// Gets this font's parsed "loca" table, used to look up each glyph's byte range within "glyf"; empty until
    /// <see cref="SetLoca"/>.
    /// </summary>
    internal SfntLoca Loca { get; private set; } = new();

    /// <summary>
    /// Gets whether <see cref="Loca"/> has been parsed.
    /// </summary>
    internal bool IsLocaResolved { get; private set; }

    /// <summary>
    /// Gets the number of glyphs, derived from <see cref="Loca"/>.
    /// </summary>
    internal int NumGlyphs => Loca.Ranges.Count;

    /// <summary>
    /// Sets the parsed "loca" table.
    /// </summary>
    internal void SetLoca(SfntLoca loca)
    {
        Loca = loca;
        IsLocaResolved = true;
    }

    /// <summary>
    /// Gets the cached path for the given glyph id, null when none has been emitted for it yet.
    /// </summary>
    internal PdfPath? GetPath(int gid)
    {
        if (_paths == null || (uint)gid >= (uint)_paths.Length)
        {
            return null;
        }

        return _paths[gid];
    }

    /// <summary>
    /// Caches the emitted path for the given glyph id.
    /// </summary>
    internal void SetPath(int gid, PdfPath path)
    {
        if (_paths == null)
        {
            _paths = new PdfPath?[NumGlyphs];
        }

        if ((uint)gid < (uint)_paths.Length)
        {
            _paths[gid] = path;
        }
    }
}
