# Snap TODO

Items are numbered per section (section.item); removing an item never renumbers the others.

## 2. Color

- 2.3 DeviceN attributes (Table 70): `Subtype` (DeviceN, NChannel), `Colorants`, `Process` (`ColorSpace`, `Components`), `MixingHints` (`Solidities`, `PrintingOrder`, `DotGain`). Rendering keeps the alternate space and tint transform.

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
- 7.8 `SnapSpotMixer.Mix` runs its own loop over every pixel; it converts one pixel and goes through `SnapGroupCompositing.ConvertGroupColors` like the group's converter, which skips transparent pixels and reuses the previous pixel's result.

## 8. Transfer function

- 8.1 Transfer function applied only where the topmost object is fully opaque (alpha 1, Normal blend, no soft mask), the default one elsewhere.
- 8.2 Transfer function through a lookup; 16-bit precision of the ICC TRC lookup.
- 8.3 The transfer function is not applied to spot components (TODO in `SnapColorConverter.cs`).

## 9. Image color space

- 9.1 One fallback for an image with no `/ColorSpace`: each decoder reports the color space its data defines, the device space of its component count (1, 3 or 4) otherwise, and the image is not drawn when there is none. JPEG from its SOF (`JpegHeader.ComponentCount`) once the header is read, instead of DeviceRGB; CCITT and JBIG2 as 1 component; raw images other than masks define none. `RawImageDecoder` guessing DeviceGray or DeviceRGB, `JpegImageDecoder`'s DeviceRGB and the resolver's `defaultComponents = 3` go away; image masks are unchanged.
- 9.2 JPX color space from the colr boxes when `/ColorSpace` is absent (7.4.9): the specification of highest precedence and best approximation, an unsupported ICC profile skipped for the next; restricted and any ICC profiles through `PdfIccColorSpaceConverter`, the enumerated baseline spaces and CMYK (12); the device space of the ordinary channel count when none is usable. `JpxHeader.ColorSpecifications` is parsed and unused.
- 9.3 JPX `/Decode` ignored when `/ColorSpace` is absent, unless `/ImageMask` is true (7.4.9).
- 9.4 JPX sYCC (enumerated 18) converted to RGB.
- 9.5 JPX palettes: the pclr and cmap boxes, the image's color space as the palette's base (7.4.9; TODO in `JpxHeaderParser`).
- 9.6 JPX vendor color spaces (method 4) fall through to the next specification.