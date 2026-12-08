# Snap TODO

Items are numbered per section (section.item); removing an item never renumbers the others.

## 1. Memory

- 1.1 Glyph stencil cost on text-heavy pages (083014_hanrei).
- 1.2 Thumbnails are never let go: scrolling the thumbnails of an 800+ page document drains all memory. A thumbnail's cache is dropped when it becomes invisible. `PdfThumbnailViewModel.IsVisible = false` disposes its request; the WPF demo sets it only from the item's `Unloaded` (`DocumentTabView.xaml.cs`), which fires only when the ListBox virtualizes its items and never when the side panel is collapsed. Report invisibility from the viewport instead.

## 2. Color

- 2.1 Separation `/None` paints nothing; Separation `/All` complements the tint on an additive output (gray `1 - tint`), both ignoring `alternateSpace` and `tintTransform`; a DeviceN whose names are all `/None` paints nothing, one mixing `/None` with other names stays as is (ISO 32000-2 8.6.6.4, 8.6.6.5). Test pages for all three.
- 2.2 ICCBased: parse and expose `/Range` (`PdfRange[]`, default [0 1] per component), used as the decode of images without `Decode` (Table 88) as Lab does; expose `/Metadata`.
- 2.3 DeviceN attributes (Table 70): `Subtype` (DeviceN, NChannel), `Colorants`, `Process` (`ColorSpace`, `Components`), `MixingHints` (`Solidities`, `PrintingOrder`, `DotGain`). Rendering keeps the alternate space and tint transform.
- 2.4 Missing `/ColorSpace` resolved from the component count the data defines: JPX from its header, JPEG from its SOF instead of DeviceRGB, CCITT and JBIG2 as 1 component; raw images are not drawn. `RawImageDecoder` guessing DeviceGray or DeviceRGB and the resolver's `defaultComponents = 3` go away.
- 2.5 Shadings and transparency groups expose their resolved color space, and against which resources it is resolved (`PdfShading.ColorSpaceReference` is internal, `PdfTransparencyGroup.ColorSpaceReference` cannot be resolved by a user). `PdfShading.GetContent` needs the resolved color space for meshes without a function and is cached per color space until then.
- 2.6 `PdfOutlineItem.Color` and the `PdfLayoutAttribute` colors (BackgroundColor, BorderColor, Color, TextDecorationColor) expose the components as written, converted only where drawn; `PdfRgbaColor` moves to the panel; `ParseHexColor` splits into the icon parser's and the Web interop's formats.
- 2.7 CMYK targets: black generation and undercolor removal on `PdfPaint`, DeviceRGB → DeviceCMYK (10.3.5) and DeviceGray → DeviceCMYK (10.3.4).
- 2.8 Black point compensation compensates toward a zero black inside the source half; its join between the source and destination halves gets a shape when a target needs it.
- 2.9 Transfer function applied only where the topmost object is fully opaque (alpha 1, Normal blend, no soft mask), the default one elsewhere.
- 2.10 One model for the transfer function on `PdfPaint`.
- 2.11 Transfer function through a lookup; 16-bit precision of the ICC TRC lookup.
- 2.12 Images: clamp Matte-recovered colors.
- 2.13 Overprint simulation (8.6.7): `OP`, `op` and `OPM` are parsed onto `PdfPaint.Overprint` and `PdfGraphicsState.OverprintMode` but never read; on an additive output a page using overprint renders in DeviceCMYK (or the output intent) and converts at the end, as `mutool draw` does.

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
- 4.3 `ExecuteCommandAsync` steps into recordings but not groups: a page group replays without yielding (thumbnails).
- 4.4 Page group as the surface's root.
- 4.5 Surface owns its root space, output conversion (in `ToImageSamples`) and converter cache.
- 4.6 `PdfSnapGrid` tolerance from float precision; reason for `CoordinateLimit`.

## 5. Verification and testing

- 5.3 Before main: issue19624: Type 3 glyph bounds still computed wrong; an earlier "fix" removed the TODO without verifying.
- 5.7 Verify that `IPdfExecutionObserver` is still used correctly: passed into the decoders, yielding between commands and between tile decodes.
- 5.8 issue14562, page 1: the mask renders with the wrong intensity/gradient.
- 5.9 issue16395: only pages 1–2 of 5 are rendered (mutool reports 5), with no failure; pages 3–5 keep their old RGBA goldens.

## 6. Other

- 6.1 Before main: soft-mask content never reaches the content tree (`IsLocal` keeps it out; the zero-size surface skips `SetSoftMask`), so `IncludeSoftMaskContent` has no effect.
- 6.2 Before main: tiling pattern cells have no `Pattern` stream scope: in-place cells add page content once per cell position, window cells add none.
- 6.3 Before main: `DrawGroupContent` keeps an open text object: a `BT` inside group or pattern-cell content closes the outer one.
- 6.4 Quarter-turned images as the aligned case, in alignment (`GetImageArea`) and in sample placement, reading sample columns as rows.
- 6.5 Stroke adjustment (`SA`).
- 6.6 Fonts to substitute in the browser (Web panel), which has no system fonts.
- 6.7 Web on raster targets: canvas targets kept for reuse, `Write` marks dirty and `scheduleFrame` flushes, placeholder requests per visible page (does not build now).
- 6.8 MAUI on raster targets (does not build now).
- 6.9 `WpfPdfPanel` does not expose its `PdfPanelContext`; `WpfPanelScriptExecutor` reads `_context` by reflection for the state log.
- 6.10 Tiling windows are always isolated; cells with a non-Normal blend mode must be drawn in place (11.6.7 NOTE 1).