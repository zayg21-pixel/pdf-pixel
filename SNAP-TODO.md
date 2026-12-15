# Snap TODO

Items are numbered per section (section.item); removing an item never renumbers the others.

## 1. Memory

- 1.1 Glyph stencil cost on text-heavy pages (083014_hanrei).
- 1.2 Thumbnails are never let go: scrolling the thumbnails of an 800+ page document drains all memory. A thumbnail's cache is dropped when it becomes invisible. `PdfThumbnailViewModel.IsVisible = false` disposes its request; the WPF demo sets it only from the item's `Unloaded` (`DocumentTabView.xaml.cs`), which fires only when the ListBox virtualizes its items and never when the side panel is collapsed. Report invisibility from the viewport instead.
- 1.3 issue17190_1 (raw Indexed 8-bit image, 19522×27655, 540 MB of samples): private memory stays 564–569 MB after switching to another file and closing, while 15 MB is alive. Not a leak: the .NET regions GC keeps freed large-object memory committed and hands it back only after about 5–15 more full GCs, which an idle app never runs (segments GC, `DOTNET_GCName=clrgc.dll`: 43 MB right after the GC; `GCConserveMemory=9`: no change). The cure is never renting the burst. `RawImageDecoder` now streams rows (`PdfObjectStream.OpenDecodedStream`), but `PdfRowImageDecoder.DecodeTiles` copies the whole region into tiles at once, and the tiler (`PdfImageCacheMode.Manual`) keeps them until the page's batch ends: still 520 MB rented. Temporary probe in `MemorySampler.Finish` (TODO) prints private memory after the final GCs. Direction: images are drawn tile by tile, tiles always read forward.
  - Grid, a separate call: the decoder returns the full tile grid for a target size (reduction factor, each tile's rectangle in samples) without decoding anything.
  - Placement on the renderer: from that grid and the image's unit-to-device matrix, the renderer works out which tiles the visible area needs and where each tile lands in device space, flips, quarter turns and skews included, per tile rather than per image.
  - Tile mode, forward: the API changes to a forward call (`GetNextTile` or similar) handing every tile of the grid out in decode order, each valid until the next; a tile outside the selected region comes back empty, much as in the old API. How a decoder produces its tiles is its own: JPEG and JPX decode per tile, raw keeps its stream open and decodes per band (one band alive, the stream never restarted), CCITT and JBIG2 may keep the whole image cached.
  - Per tile: decode → convert color (palette lookup before reduction, so Indexed images reduce by averaging colors) → draw with that tile's placement.
  - Snap today pulls by device rows (`geometry.Draw(painter)` → `SnapImagePainter.PaintRow` → placement → `PdfImageOutputRows` → `PdfImageTileRowReader`); tile drawing turns this around: one `_surface.Draw` per tile with the tile's own footprint source. Compositing (`PaintRow`, clip, overprint, kept components) is per pixel and the image footprint covers 0 or 1 (`SnapRectangleSource`, `SnapOutlineSource` with `areaCoverage: false`), so disjoint pixel sets drawn in any order give the same result.
  - Ownership is on the reduced grid, not the decoded tiles: Snap samples the image reduced to about device resolution (`PdfImageRowResizeStep`), and one reduced pixel's box can take samples from two tiles. A tile draws the reduced pixels whose whole box is decoded so far; the rest carry over: a strip up to the box width to the next tile of the band, a strip of box-height rows across the full width to the next band. Interpolation carries 1. The power-of-two reduction of the convert stage stays within a tile when the tile size is a multiple of the factor.
  - Pixel centers on shared edges: turned and skewed tiles share footprint edges, so the rasterizer's pixel-center test must be half-open (left and top in, right and bottom out) for each center to land in exactly one tile. Not checked yet.
  - Stencils: `SnapAreaStencil` adds one quadrilateral per painting run; a run cut at a tile edge adds two opposite edges at the same x, which cancel under the nonzero rule, so per-tile edges rasterized once give the same coverage. `SnapAlignedStencil` coverage is a count of samples, so tiles add into a coverage buffer of the visible device area that composites once.
  - A separate soft mask (`/SMask`) or `/Mask` stencil has its own grid, and the matte needs the mask at every pixel: the mask is drawn by tiles into a buffer of the visible device area first, then every color tile composites against it. 1 MB for a 512×512 panel tile, about 140 MB for a 5000×7000 whole-page render: for large targets keep it at the mask's reduced resolution or banded. Open. `SoftMaskInData` (alpha in the same grid), color key, Decode and palette are per sample and stay in the tile.
  - `PdfImagePixelDecoder` (whole-image decoding on the public API) reads through `PdfImageTileRowReader` too and moves to the forward tiles; it may assemble rows internally.
  - Placement per tile should also settle the quarter-turn TODO in `SnapTransformedImagePlacement`: a turned tile becomes an aligned placement with its axes swapped.
  - Cache converted tiles (keyed by reduction factor and target color space) instead of decoded ones: decide later, not needed for the memory fix.

## 2. Color

- 2.2 ICCBased: parse and expose `/Range` (`PdfRange[]`, default [0 1] per component), used as the decode of images without `Decode` (Table 88) as Lab does; expose `/Metadata`.
- 2.3 DeviceN attributes (Table 70): `Subtype` (DeviceN, NChannel), `Colorants`, `Process` (`ColorSpace`, `Components`), `MixingHints` (`Solidities`, `PrintingOrder`, `DotGain`). Rendering keeps the alternate space and tint transform.
- 2.4 Missing `/ColorSpace` resolved from the component count the data defines: JPX from its header, JPEG from its SOF instead of DeviceRGB, CCITT and JBIG2 as 1 component; raw images are not drawn. `RawImageDecoder` guessing DeviceGray or DeviceRGB and the resolver's `defaultComponents = 3` go away.
- 2.5 Shadings and transparency groups expose their resolved color space, and against which resources it is resolved (`PdfShading.ColorSpaceReference` is internal, `PdfTransparencyGroup.ColorSpaceReference` cannot be resolved by a user). `PdfShading.GetContent` needs the resolved color space for meshes without a function and is cached per color space until then.
- 2.6 `PdfOutlineItem.Color` and the `PdfLayoutAttribute` colors (BackgroundColor, BorderColor, Color, TextDecorationColor) expose the components as written, converted only where drawn; `PdfRgbaColor` moves to the panel; `ParseHexColor` splits into the icon parser's and the Web interop's formats.
- 2.8 Black point compensation compensates toward a zero black inside the source half; its join between the source and destination halves gets a shape when a target needs it.
- 2.9 Transfer function applied only where the topmost object is fully opaque (alpha 1, Normal blend, no soft mask), the default one elsewhere.
- 2.10 One model for the transfer function on `PdfPaint`.
- 2.11 Transfer function through a lookup; 16-bit precision of the ICC TRC lookup.
- 2.12 Images: clamp Matte-recovered colors.

## 3. Performance

- 3.2 Type 3 image stencils rasterized once per quarter-pixel position.
- 3.3 Type 3 glyph recordings cached.
- 3.4 Knockout groups: pixels of an opaque Normal element composited as source over.
- 3.5 Group shape plane only for layers with a knockout ancestor.
- 3.6 Cache mask recordings.
- 3.7 Shading cache per execution context.
- 3.8 Cache source work repeated per tile (tiling period cells, shading grids).
- 3.9 `PdfImageRowResizeStep`: integer sums for codes, float sums for floats, instead of `double` for every format.
- 3.10 General vectorization of compositing for RGB and CMYK; storage layout.

## 4. Snap architecture

- 4.1 Before main: split the mega classes: `SnapRasterizer` (867 lines), `SnapLayer` (result creation and rectangle math are not layer work), `SnapBlendFunctions` (558), `PdfSnapSurface.Image` (472).
- 4.2 Sources behind one interface; shading pattern as a shading source without a group layer.
- 4.4 Page group as the surface's root.
- 4.5 Surface owns its root space, output conversion (in `ToImageSamples`) and converter cache.
- 4.6 `PdfSnapGrid` tolerance from float precision; reason for `CoordinateLimit`.

## 6. Other

- 6.1 Before main: soft-mask content never reaches the content tree (`IsLocal` keeps it out; the zero-size surface skips `SetSoftMask`), so `IncludeSoftMaskContent` has no effect.
- 6.2 Before main: tiling pattern cells have no `Pattern` stream scope: in-place cells add page content once per cell position, window cells add none.
- 6.3 Before main: `DrawGroupContent` keeps an open text object: a `BT` inside group or pattern-cell content closes the outer one.
- 6.4 Quarter-turned images as the aligned case, in alignment (`GetImageArea`) and in sample placement, reading sample columns as rows.
- 6.5 Stroke adjustment (`SA`).
- 6.6 Fonts to substitute in the browser (Web panel), which has no system fonts.
- 6.8 MAUI on raster targets, then back into `PdfPixel.slnx` (does not build now; `PdfPixel.Demo.Maui` and `PdfPixel.PdfPanel.Maui` are out of the solution and CI).
- 6.9 `WpfPdfPanel` does not expose its `PdfPanelContext`; `WpfPanelScriptExecutor` reads `_context` by reflection for the state log.
- 6.10 Tiling windows are always isolated; cells with a non-Normal blend mode must be drawn in place (11.6.7 NOTE 1).

## 7. Spot colorants and overprint (plan for 2026-12-09)

- 7.1 `PdfCommandExecutionParameters.ApplyOverprint` is the host's choice (Acrobat's default is only for PDF/X files); the panel needs it in `PdfPageTileSettings` beside `Antialias` and a setting in the demos, and the root needs its own spot colorants for printing to separations.
- 7.7 The transfer function is not applied to spot components (TODO in `SnapColorConverter.cs`).
- 7.8 `SnapSpotMixer.Mix` runs its own loop over every pixel; it converts one pixel and goes through `SnapGroupCompositing.ConvertGroupColors` like the group's converter, which skips transparent pixels and reuses the previous pixel's result.

issue17190 - something sinister is going on here, cache shows that 800 MB is held after ANOTHER file is open.