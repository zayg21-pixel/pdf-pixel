# Memory

| # | Item |
|---|---|
| 1 | Glyph stencils: `SnapGlyphStencilCache` is one per typeface in `SnapCache`, never evicted, unbounded; move to the pool with a byte capacity and a largest cached glyph size, `PdfSnapSurfaceParameters` disposing them |
| 4 | One locking model for `PdfDocumentObjectCache` and the pool (the pool locks internally, the object cache relies on `DocumentLocker`) |
| 5 | Web on raster targets: canvas targets kept for reuse, `Write` marks dirty and `scheduleFrame` flushes, placeholder requests per visible page (does not build now) |
| 6 | MAUI on raster targets (does not build now) |
| 7 | `WpfPdfPanel` does not expose its `PdfPanelContext`; `WpfPanelScriptExecutor` reads `_context` by reflection for the state log |
| 8 | Pool without a lock: every `Rent`/`Release` takes `PdfMemoryPool._locker` because the panel's UI thread and worker share the document's pool; investigate one pool per thread instead (bug1791583: `PdfMemoryPool.Rent` 3.6% of the page's samples). Related to 4 |
