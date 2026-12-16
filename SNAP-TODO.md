# Snap TODO

Items are numbered per section (section.item); removing an item never renumbers the others.

## 4. Snap architecture

- 4.1 Before main: split the mega classes: `SnapRasterizer` (867 lines), `SnapLayer` (result creation and rectangle math are not layer work), `SnapBlendFunctions` (558), `PdfSnapSurface.Image` (472).
- 4.2 Sources behind one interface; shading pattern as a shading source without a group layer.
- 4.4 Page group as the surface's root.
- 4.5 Surface owns its root space, output conversion (in `ToImageSamples`) and converter cache.
- 4.6 `PdfSnapGrid` tolerance from float precision; reason for `CoordinateLimit`.

## 6. Other

- 6.2 Before main: tiling pattern cells have no `Pattern` stream scope: in-place cells add page content once per cell position, window cells add none.
- 6.3 Before main: `DrawGroupContent` keeps an open text object: a `BT` inside group or pattern-cell content closes the outer one.
- 6.4 Quarter-turned images as the aligned case, in alignment (`GetImageArea`) and in sample placement, reading sample columns as rows.
- 6.5 Stroke adjustment (`SA`).
- 6.6 Fonts to substitute in the browser (Web panel), which has no system fonts.
- 6.8 MAUI on raster targets, then back into `PdfPixel.slnx` (does not build now; `PdfPixel.Demo.Maui` and `PdfPixel.PdfPanel.Maui` are out of the solution and CI).
- 6.9 `WpfPdfPanel` does not expose its `PdfPanelContext`; `WpfPanelScriptExecutor` reads `_context` by reflection for the state log.
- 6.10 Tiling windows are always isolated; cells with a non-Normal blend mode must be drawn in place (11.6.7 NOTE 1).

## 7. Spot colorants and overprint

- 7.1 `PdfCommandExecutionParameters.ApplyOverprint` is the host's choice (Acrobat's default is only for PDF/X files); the panel needs it in `PdfPageTileSettings` beside `Antialias` and a setting in the demos, and the root needs its own spot colorants for printing to separations.
- 7.8 `SnapSpotMixer.Mix` runs its own loop over every pixel; it converts one pixel and goes through `SnapGroupCompositing.ConvertGroupColors` like the group's converter, which skips transparent pixels and reuses the previous pixel's result.

## 8. Transfer function

- 8.1 Transfer function applied only where the topmost object is fully opaque (alpha 1, Normal blend, no soft mask), the default one elsewhere.
- 8.2 Transfer function through a lookup; 16-bit precision of the ICC TRC lookup.
- 8.3 The transfer function is not applied to spot components (TODO in `SnapColorConverter.cs`).

## 9. Type 3 text command

- 9.1 A Type 3 text command in place of one `DrawGroupCommand` per glyph, holding per glyph its character, its recording and whether it is uncolored, with the fill and stroke paints as `DrawShapedTextCommand` carries them.
- 9.4 Uncolored glyph stencils in the `PdfSnapCache` glyph stencil cache: key font object + character code + 2×2 matrix + subpixel offset + the stroke paint's `StrokeStyle` when the glyph strokes with inherited values; rasterized as coverage, element alpha 1, the command's paint applying alpha, blend mode and soft mask. A glyph setting its own alpha or blend mode with `gs` is not cached (what Acrobat does with `gs` in a d1 glyph to be checked).
- 9.5 Colored glyphs cached: a separate concept, keyed by the parts of `PdfPaint` the glyph inherits.
- 9.6 Glyph recordings cached in the core so a show does not re-evaluate the glyph's content stream: keyed by what the recording takes from the inherited state.

## 10. Performance

- 10.2 Generic compositing kernels (`ComposeElement`, `ComposeGroup` and siblings) re-read `row.Count`, `ConstantAlpha` and `AlphaIsShape` per pixel, spill their flags and step streams that are constant.
- 10.3 `SnapImagePainter.PaintRow` converts color one pixel at a time (`SnapColorConverter.Convert`), even for identity conversions; convert whole rows.
- 10.4 Text: every run of a glyph row goes through the whole `PaintRow` → `Compose` → `MarkPainted` → `Open` → kernel chain for 3–10 pixels; measure the per-run cost.
- 10.5 Type 1 fonts: glyph outlines straight from the Type 1 program; Snap does not need the CFF conversion (2.6% of the short analyze).
- 10.6 `100mb.pdf` renders slower than before: 80% of its time is JPEG baseline decoding (`JpegBaselineDecoder.ProduceNextBand`).
- 10.7 `Profiler` CPU report: the module filter is case-sensitive and drops about half the Snap samples (`pdfpixel.snap`); frames outside PdfPixel should be charged to the nearest PdfPixel caller.