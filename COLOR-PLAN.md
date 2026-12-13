# Color rework plan

Status: draft, not approved. Nothing is implemented until approved; the rework then lands in one go.

## Decisions

| # | Decision |
|---|---|
| D1 | One mapping type, `PdfDeviceColorMapping`: three optional slots (Gray, Rgb, Cmyk). `PdfDeviceProfiles` goes. |
| D2 | Fallback chain for a device color space: the mapping of the group (Default color spaces of its host's resources) → the root mapping (`PdfCommandExecutionParameters.DeviceColorMapping`: page output intent → document output intent, or the host's own) → the device converter's own conversion. |
| D3 | The chain is resolved at the last stage of a conversion, in the Snap color converter, for source and target alike. No color space is mapped earlier. |
| D4 | A group has exactly one mapping, known when it opens. Nothing stores a mapping with a color space: `PdfPaint` loses `DeviceColorMapping`, `PdfSpotColorSpace` goes. |
| D5 | A hit in the group's mapping makes the color CIE-based (ISO 32000-2 8.6.5.6): device-only rules (nonzero overprint mode, DeviceGray → DeviceCMYK as black only) stop applying. A hit in the root mapping, or the device converter's own conversion, keeps it a device color. |
| D6 | Device converters define their own profile connection space conversion: `PdfDeviceGrayColorSpaceConverter` (sRGB gray), `PdfDeviceRgbColorSpaceConverter` (sRGB), `PdfDeviceCmykColorSpaceConverter` (the bundled CMYK profile). The chain never breaks. `PdfStandardGrayColorSpaceConverter` and `PdfStandardRgbColorSpaceConverter` go. |
| D7 | The native blending space of an overprinting page group is `PdfDeviceCmykColorSpaceConverter`, resolved through the chain like any device space. |
| D8 | Color converter and spot mixer are one concept: the mixing is part of the converter, not a separate object. |
| D9 | A group is a grouping of commands by host, as in the PDF model: page, form, tiling pattern cell, Type 3 glyph, annotation appearance, soft mask. It holds how its recording is drawn, not the recording itself. A group may have a transparency group; a form without `/Group` is a group whose transparency group is null. |
| D10 | A group has its own ink list: the spot color spaces its host's resources declare, without walking into other hosts. An ink's appearance is its space from the group declaring it, converted with that group's mapping. The page group's ink components are the names from its own list and the lists of the groups nested in it; at the root conversion each name takes its appearance from the first group declaring it, in walk order. Different alternates for one name are the file's ambiguity and are not resolved. |

## Step 0: groups

Before step 1; both sides.

| # | Change |
|---|---|
| 0.1 | Group (model): matrix, the host's mapping, the host's ink list, optional transparency group. Transparency group: color space as written, isolated, knockout, compositing paint (alpha, blend mode, soft mask at `Do`). |
| 0.2 | One draw command: recording + group. `DrawRecordingCommand` and `DrawGroupCommand` merge into it; `PdfGroupSource` and `PdfTransparencyGroupContext` are replaced by the group and the transparency group. |
| 0.3 | Every inner recording is drawn through a group: page content, forms with and without `/Group`, tiling pattern cells, Type 3 glyphs, annotation appearances, soft masks, the 11.7.4.4 implicit groups, annotation opacity. |
| 0.4 | What is computed from the commands (bounds, `SingleElement`, `UsesOverprint`) belongs to the recording, not to the group. |
| 0.5 | Pattern content belongs to the paint (ISO 32000-2 8.7): the pattern carries its content recording and tiling; an uncolored pattern's tint is the paint's own color. `DrawPathCommand` is path + paint; `DrawRecordingCommand.TintPaint` and `DrawPathCommand.Source` go. |
| 0.6 | Snap: the current group is part of the graphics state; drawing a group sets it and the restore at its end brings back the outer one. A transparency group opens a layer, which keeps the group it represents; a group without one paints into the current target. |

## Step 1: mapping and fallback chain

Independent of step 2.

| # | Change |
|---|---|
| 1.1 | `PdfResourceNode` builds its `PdfDeviceColorMapping` from DefaultGray/DefaultRGB/DefaultCMYK (as now); the document and the page build theirs from their output intents. An empty slot means no override. |
| 1.2 | `PdfCommandExecutionParameters.DeviceColorMapping` replaces `PdfCommandExecutionParameters.DeviceProfiles`. Hosts set it from the page (page → document); Gold sets its `Profiles` folder where the page leaves a slot empty. |
| 1.3 | The group's mapping (0.1) is the `PdfDeviceColorMapping` of its host's resources. |
| 1.4 | The Snap color converter takes the source color space as written with the current group's mapping, the target color space as written with the mapping of the layer's group, and the root mapping; `SnapColorConverterKey` carries them in place of `DeviceColorMapping` and `DeviceProfiles`. `PdfColorTransformFactory` resolves device spaces through them by D2, passing the source mapping into Indexed bases, Pattern underlying spaces and Separation/DeviceN alternates as it does now. |
| 1.5 | Group compositing converts the group's `/CS` (ISO 32000-2 Table 145) with the mapping of the layer's group instead of `PdfDeviceColorMapping.None`. |
| 1.6 | Every early `Map` call goes: `PdfSnapSurface.Image` (samples and indexed base), `SnapSpotMixer.GetSolid`, `SnapColorConverter.IsIdentity`. |
| 1.7 | `PdfPaint.DeviceColorMapping`, `PdfPaint.WithDeviceColorMapping` and the mapping arguments of `WithSolidColor` and `WithColorSpace` go. |
| 1.8 | The ink list is per host (D10): each host's resources give the spot color spaces they declare themselves. The page group, which lays out its ink components when it opens, collects them from the page's host and every host nested in it (forms, tiling patterns, Type 3 fonts), each with that host's mapping, as the walk does now. `PdfSpotColorSpace` and the mappings in `SnapSpotColorants` go. |
| 1.9 | Move the profile connection space conversions of `PdfStandardGrayColorSpaceConverter`, `PdfStandardRgbColorSpaceConverter` and the bundled CMYK profile into the three device converters; delete the two standard converters, `PdfDeviceProfiles`, `IsDeviceCmyk` and `SnapLayer.DeviceProfiles`. |
| 1.10 | Conversions outside a replay take their mappings from the caller: whole-image decoding (not `image.Document`), annotation paints. |

## Step 2: one converter

| # | Change |
|---|---|
| 2.1 | A page group pixel (process components and ink components) is converted by one converter; the ink mixing is a transform inside it, built by `PdfColorTransformFactory` from each ink's appearance (D10). |
| 2.2 | One per-pixel loop and one device fallback; `SnapSpotMixer` as a separate object and cache entry goes. Covers SNAP-TODO 7.8. |
| 2.3 | `SnapLayer.GetGroupConverter` and `SnapLayer.GetSpotMixer` become one method. |
