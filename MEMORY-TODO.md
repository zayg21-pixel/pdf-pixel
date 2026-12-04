# Memory

| # | Item |
|---|---|
| 1 | Glyph stencils: `SnapGlyphStencilCache` is one per typeface in `SnapCache`, never evicted, unbounded; move to the pool with a byte capacity and a largest cached glyph size |
| 2 | Color converters: `PdfDeviceProfiles.FromPage` builds a new instance per page and `SnapColorConverterCache` compares by reference, so every page adds a cache; key by value |
| 3 | `SnapCache` in `PdfSnapSurfaceParameters` takes the `SnapScratchBuffer` too (one surface at a time per parameters), and the parameters dispose it once 1 rents from the pool |
| 4 | One locking model for `PdfDocumentObjectCache` and the pool (the pool locks internally, the object cache relies on `DocumentLocker`) |
| 5 | Web on raster targets: canvas targets kept for reuse, `Write` marks dirty and `scheduleFrame` flushes, placeholder requests per visible page (does not build now) |
| 6 | MAUI on raster targets (does not build now) |
| 7 | `WpfPdfPanel` does not expose its `PdfPanelContext`; `WpfPanelScriptExecutor` reads `_context` by reflection for the state log |
