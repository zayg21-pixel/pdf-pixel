# Pooling

One `PdfMemoryPool` (PdfPixel.Memory, thread-safe) for every large memory use, counted per category: 0–31 PdfPixel (`PdfMemoryCategory`), 32–63 Snap (`PdfSnapMemoryCategory`), 64–127 other uses. Step 1: PdfPixel and Snap. Step 2: PdfPanel and its hosts.

## Done

| Area | What |
|---|---|
| Pool | `PdfMemoryPool`, `PdfMemoryBlock` (struct, dispose idempotent), `PdfMemoryBlockWriter`, `PdfMemoryBlockStream`, `PdfPinnedMemory`; lock around `Rent`/`Release` |
| Document | `PdfDocumentReader` takes the pool; `IPdfDocument.MemoryPool`; `PdfStreamDecoder` decodes only into it |
| Streams | page content into one block; forms, tiling cells, soft masks, meshes, xref, functions, CMaps, CIDToGIDMaps, JBIG2 globals released after parsing; object streams and Type 3 glyph procedures own their blocks; fonts read a `PdfMemoryBlockStream` |
| Images | decoded tiles and whole images in `PdfImageCache` (32 MB, oldest dropped); JPEG/JPX keep only their header, stream rented per draw; JPX readers only on a cache miss (`JpxTileLayout`); `IPdfImageCache`, `PdfSnapImageCache` removed |
| Snap | layers, root, soft masks, image rows, tiling windows on the pool; `PdfSnapMemoryPool`, `SnapMemoryBlock` removed; `PdfImageSamples` and the row pipeline over `Memory<byte>` |
| Panel | scheduler passes the document's pool to Snap; tiler and thumbnail surfaces and rasters in flight on the pool (`PdfPanelMemoryCategory`), `PdfPageRasterPool` removed; tiles and thumbnails drawn on host `IPdfPanelRasterTarget`s rented from `IPdfPanelRasterTargetFactory`; thumbnails as `PdfPanelThumbnailRequest`s; WPF and PanelDiagnostics migrated |

## Open: step 1

| # | Item |
|---|---|
| 1 | Glyph stencils (`SnapGlyphStencilCache`, unbounded): on the pool with a capacity, a largest stencil size above which the path is rasterized directly, clipped to the draw limits; parameters |
| 2 | Image cache capacity and tile size from parameters (`[HIGH]` TODO on `PdfImageDecoder`) |
| 3 | Shading and mesh grids on the pool (`new float[]` per draw) |
| 4 | `SnapScratchBuffer` working rows and clip buffer bounded (grow only) |
| 5 | JBIG2 allocator interface wrapped by `Jbig2ImageDecoder` like `IJbig2ExecutionObserver`; no page copy |
| 6 | JPX allocator interface wrapped by `JpxImageDecoder` the same way; tile planes still `new int[]` |

## Open: step 2 (PdfPanel)

| # | Item |
|---|---|
| 1 | One locking model for `PdfDocumentObjectCache` and the pool (the pool locks internally, the object cache relies on `DocumentLocker`) |
| 2 | One pool per host, shared across documents (`[HIGH]` TODO in `PdfPageContentTiler`) |
| 3 | Web on raster targets: canvas targets kept for reuse, `Write` marks dirty and `scheduleFrame` flushes, placeholder requests per visible page (does not build now) |
| 4 | MAUI on raster targets |
| 5 | WPF, Web, MAUI, PanelDiagnostics create the pool and pass it to every `PdfPanelDocument` |
