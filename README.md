# PDF Pixel

> [!CAUTION]
> ## 🚧 Major rework in progress 🚧
> PDF Pixel is in the middle of a large rework: the renderer and the viewer panel are being rebuilt. Until it is done,
> the public API changes without notice, and parts of the library are incomplete or broken. Do not use this branch for
> anything you depend on.

[![NuGet](https://img.shields.io/nuget/v/PdfPixel.svg)](https://www.nuget.org/packages/PdfPixel/)
[![Publish NuGet Package](https://github.com/zayg21-pixel/pdf-pixel/actions/workflows/nuget-publish.yml/badge.svg)](https://github.com/zayg21-pixel/pdf-pixel/actions/workflows/nuget-publish.yml)
[![CI](https://github.com/zayg21-pixel/pdf-pixel/actions/workflows/ci.yml/badge.svg)](https://github.com/zayg21-pixel/pdf-pixel/actions/workflows/ci.yml)

PDF Pixel is a native C# PDF library for .NET, designed for specification-compliant PDF rendering. Pages are drawn by its own renderer, PdfPixel.Snap, written entirely in managed code. It depends on no external PDF framework: only standard Microsoft libraries, bundled Adobe CMap resources for character mapping and the bundled URW Core 35 fonts for the Standard 14 fonts. A viewer panel embeds PDF viewing in WPF and browser applications.

---

## Documentation

- [PdfPixel.Examples](PdfPixel.Examples) — a console project with runnable examples: rendering a PDF page, exporting it to PNG, PWG Raster and PSD, extracting its text and images, applying ICC transforms, decoding JPEG, JPEG 2000, JBIG2, CCITT and TIFF, and decoding and encoding PNG

---

## Feature Support

### Images
- ✅ CCITT (G3, G4)
- ✅ JBIG2
- ✅ JPEG
- ✅ JPEG 2000 (JPX)

### Stream Filters
- ✅ Flate
- ✅ LZW
- ✅ ASCII Hex
- ✅ ASCII 85
- ✅ Run Length
- ✅ Predictors
- ✅ Crypt

### Fonts
- ✅ Type 1 (PostScript)
- ✅ Type 3 (User-defined)
- ✅ TrueType
- ✅ OpenType
- ✅ CID Fonts

### Shading
- ✅ Type 1 — Function-based
- ✅ Type 2 — Axial
- ✅ Type 3 — Radial
- ✅ Type 4 — Free-form Gouraud triangle mesh
- ✅ Type 5 — Lattice-form Gouraud triangle mesh
- ✅ Type 6 — Coons patch mesh
- ✅ Type 7 — Tensor-product patch mesh

### Functions
- ✅ Type 0 — Sampled
- ✅ Type 2 — Exponential interpolation
- ✅ Type 3 — Stitching
- ✅ Type 4 — PostScript calculator

### Color Management
- ✅ DeviceGray, DeviceRGB, DeviceCMYK
- ✅ CalGray, CalRGB, Lab
- ✅ ICC profiles (v2, v4)
- ✅ Indexed
- ✅ Separation, DeviceN
- ✅ Pattern
- ✅ Overprint *(`/OP`, `/op`)* and overprint modes *(`/OPM`, standard and nonzero)*
- ✅ Overprint simulation *(a page is composited in its process and spot colorants, then shown in RGB or any other output color space)*
- ✅ Spot color mixing
- ✅ CMYK and separations output *(process and spot colorants as channels of their own)*

### Transparency
- ✅ Blend modes
- ✅ Isolated and knockout groups
- ✅ Text knockout
- ✅ Soft masks *(alpha and luminosity)*

### Export
- ✅ PNG
- ✅ PWG Raster *(driverless printing)*
- ✅ PSD *(process and spot colorants as separate channels)*

### Encryption
- ✅ RC4 40–128-bit *(R2–R4)*
- ✅ AES-128 *(R4)*
- ✅ AES-256 *(R5, R6)*
- ✅ Crypt filters
- 🔲 Public-key security handler (`Adobe.PubSec`) *(planned; decryption requires the recipient's certificate and private key, not available in Browser WASM)*
- ❌ Proprietary DRM security handlers *(e.g. Adobe LiveCycle Rights Management, Microsoft IRM; keys are issued by the vendor's server)*

### Annotations
- ✅ Text
- ✅ Line, Square, Circle, Polygon, PolyLine
- ✅ Highlight, Underline, Squiggly, StrikeOut
- ✅ Ink
- ✅ Link
- ✅ Popup
- ✅ File Attachment
- ✅ Stamp
- ✅ Caret
- ✅ FreeText
- ✅ Redact
- ✅ Widget (AcroForm)
- ❌ Sound, Movie, Screen, 3D

### Interactive & Scripting
- ✅ Text Extraction
- ✅ Outlines (bookmarks)
- ✅ Optional content (layers)
- ✅ Article threads
- ✅ Attachments
- 🔲 Portable collections (PDF Portfolios)
- 🔲 Presentation mode *(page transitions, automatic advance and sub-page navigation)*
- 🔲 JavaScript *(through an external handler)*
- ❌ XFA

### Actions
- ✅ GoTo, GoToR *(local and remote destinations, including structure destinations)*
- ✅ GoToE *(embedded go-to: the path through parent and child documents, by embedded file name or file attachment annotation)*
- ✅ URI
- ✅ Launch *(file specification and Windows launch parameters)*
- ✅ Named *(NextPage, PrevPage, FirstPage, LastPage; other names are exposed as written)*
- ✅ SetOCGState
- ✅ Thread
- ✅ Hide
- ✅ Action chains (`/Next`)
- ✅ Triggers: document open, page open and close, outline items, link annotations, form fields
- 🔲 Additional actions of form fields (`/AA`)
- ✅ ResetForm
- 🔲 SubmitForm, ImportData *(planned with saving and submitting forms)*
- 🔲 GoToDp *(planned with document parts)*
- 🔲 Trans *(planned with presentation mode)*
- 🔲 JavaScript *(planned with an external handler)*
- ❌ Sound, Movie, Rendition, GoTo3DView, RichMediaExecute

### Viewer (PdfPanel)

| Feature | Core (`PdfPanel`) | WPF | Web | WinForms | Avalonia | MAUI |
|---|---|---|---|---|---|---|
| Content rendering | ✅ | ✅ | ✅ | ❌ | ❌ | ❌ |
| Annotation rendering | ✅ | ✅ | ✅ | ❌ | ❌ | ❌ |
| User graphics | ✅ | ✅ | ✅ *(overlay canvas)* | ❌ | ❌ | ❌ |
| View manipulation (zoom, scroll, rotation) | ✅ | ✅ | ✅ | ❌ | ❌ | ❌ |
| Page layout | ✅ | ✅ | ❌ | ❌ | ❌ | ❌ |
| Presentation mode | ❌ | ❌ | ❌ | ❌ | ❌ | ❌ |
| Thumbnails | ✅ | ✅ | ✅ | ❌ | ❌ | ❌ |
| Page labels | ✅ | ✅ | ✅ | ❌ | ❌ | ❌ |
| Text selection | ✅ | ✅ | ✅ | ❌ | ❌ | ❌ |
| Content extraction | ✅ | ✅ | ✅ | ❌ | ❌ | ❌ |
| Text search | ✅ | ✅ | ✅ | ❌ | ❌ | ❌ |
| Content interaction (hover, image selection) | ✅ | ✅ | ✅ | ❌ | ❌ | ❌ |
| Annotation interaction (popups, hover) | ✅ | ✅ | ✅ | ❌ | ❌ | ❌ |
| Same-document navigation (links, destinations) | ✅ | ✅ | ✅ | ❌ | ❌ | ❌ |
| Host-handled actions (URI, GoToR, …) | ✅ | ✅ | ⚠️ *(GoToE not supported)* | ❌ | ❌ | ❌ |
| Interactive forms | ✅ | ✅ | ⚠️ *(no keyboard input yet)* | ❌ | ❌ | ❌ |
| Optional content / layers | ✅ | ✅ | ✅ | ❌ | ❌ | ❌ |
| Outlines / bookmarks | ✅ | ✅ | ✅ | ❌ | ❌ | ❌ |
| File attachments | ✅ | ✅ | ✅ | ❌ | ❌ | ❌ |

---

## Release Plan

### Stage 1 ✅
- ~~Bug fixes, complete TODOs~~
- ~~Add Examples project~~
- ~~Release NuGet packages:~~
  - ~~`PdfPixel`~~
  - ~~`PdfPixel.Color`~~
  - ~~`PdfPixel.Fonts`~~
  - ~~`PdfPixel.PostScript`~~
  - ~~`PdfPixel.Ccitt`~~
  - ~~`PdfPixel.Jpg`~~
  - ~~`PdfPixel.Jpx`~~
  - ~~`PdfPixel.Jbig2`~~

### Stage 2 ✅
- ~~Finalize PdfPixel.PdfPanel and demo projects for WPF and WASM (Web)~~
- ~~Stage 2 bug fixes~~
- ~~Implement text extraction and text selection~~
- ~~Implement `PdfPixel.Tiff`~~
- ~~Add AcroForm / Widget annotation support: rendering, editing and reset of form fields~~
- ~~Add digital signature reading: signature fields and dictionaries (`/V`)~~
- ~~Documentation~~
- ~~Release NuGet packages:~~
  - ~~`PdfPixel.Tiff`~~
  - ~~`PdfPixel.PdfPanel`~~
  - ~~`PdfPixel.PdfPanel.Wpf`~~
  - ~~`PdfPixel.PdfPanel.Web`~~

### Stage 3
- Save and submit forms: export field values, save them into the PDF, and the SubmitForm and ImportData actions
- Add digital signature verification: field lock and seed value dictionaries (`/Lock`, `/SV`), `/Perms` (DocMDP, UR3) and `/DSS` validation data
- Add AESV4 crypt filter (ISO/TS 32003) and integrity protection (ISO/TS 32004)
- Add presentation mode, viewer preferences and page boundary display: page transitions (`/Trans`, transition actions), sub-page navigation (`/PresSteps`), automatic advance (`/Dur`), `/ViewerPreferences` and `/BoxColorInfo`
- Add portable collections (PDF Portfolios): `/Collection` (schema, sort, folders, initial document) and collection items (`/CI`)
- Add document parts: `/DPartRoot` hierarchy (page ranges, `/DPM` metadata) and the GoToDp action
- Add WinForms, Avalonia and MAUI support
- Investigate rich text (`RC`) and default style strings (`DS`) for FreeText and fields: support or drop
- Unit tests with full test coverage

---

## License

PDF Pixel is licensed under the [MIT License](LICENSE). Bundled third-party resources keep their own licenses, each recorded next to the project that embeds it:

- [PdfPixel/NOTICE.txt](PdfPixel/NOTICE.txt)
- [PdfPixel.Fonts/NOTICE.txt](PdfPixel.Fonts/NOTICE.txt)

Every package carries the notices for the assemblies it ships, under `notices/`.
