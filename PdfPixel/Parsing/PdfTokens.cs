using PdfPixel.Objects;
using System;

namespace PdfPixel.Parsing;

/// <summary>
/// PDF dictionary key constants.
/// </summary>
internal static class PdfTokens
{
    // Dictionary Key Constants (as PdfString for dictionary lookups)
    public static readonly PdfString RootKey = (PdfString)"Root"u8;
    public static readonly PdfString PagesKey = (PdfString)"Pages"u8;
    public static readonly PdfString PageKey = (PdfString)"Page"u8;
    public static readonly PdfString TypeKey = (PdfString)"Type"u8;
    public static readonly PdfString CountKey = (PdfString)"Count"u8;
    public static readonly PdfString KidsKey = (PdfString)"Kids"u8;
    public static readonly PdfString MediaBoxKey = (PdfString)"MediaBox"u8;
    public static readonly PdfString ContentsKey = (PdfString)"Contents"u8;
    public static readonly PdfString ResourcesKey = (PdfString)"Resources"u8;
    public static readonly PdfString CatalogKey = (PdfString)"Catalog"u8;
    public static readonly PdfString FilterKey = (PdfString)"Filter"u8;
    public static readonly PdfString RotateKey = (PdfString)"Rotate"u8;
    public static readonly PdfString CropBoxKey = (PdfString)"CropBox"u8;
    public static readonly PdfString BleedBoxKey = (PdfString)"BleedBox"u8;
    public static readonly PdfString TrimBoxKey = (PdfString)"TrimBox"u8;
    public static readonly PdfString ArtBoxKey = (PdfString)"ArtBox"u8;
    public static readonly PdfString ParentKey = (PdfString)"Parent"u8;
    public static readonly PdfString LengthKey = (PdfString)"Length"u8; // also used in encryption dictionary
    public static readonly PdfString DLKey = (PdfString)"DL"u8;           // decoded stream length
    public static readonly PdfString VKey = (PdfString)"V"u8;             // encryption version
    public static readonly PdfString RKey = (PdfString)"R"u8;             // encryption revision
    public static readonly PdfString PKey = (PdfString)"P"u8;             // permissions
    public static readonly PdfString EncryptMetadataKey = (PdfString)"EncryptMetadata"u8; // encrypt metadata flag
    public static readonly PdfString OKey = (PdfString)"O"u8;             // used in linearization and encryption dictionaries
    public static readonly PdfString UKey = (PdfString)"U"u8;             // encryption dictionary user entry
    public static readonly PdfString OEKey = (PdfString)"OE"u8;           // encryption dictionary owner encrypted key (R>=5)
    public static readonly PdfString UEKey = (PdfString)"UE"u8;           // encryption dictionary user encrypted key (R>=5)
    public static readonly PdfString PermsKey = (PdfString)"Perms"u8;     // encryption dictionary permissions (R>=5)
    public static readonly PdfString StmFKey = (PdfString)"StmF"u8;       // encryption stream crypt filter name
    public static readonly PdfString StrFKey = (PdfString)"StrF"u8;       // encryption string crypt filter name
    public static readonly PdfString EffKey = (PdfString)"EFF"u8;         // encryption embedded file crypt filter name
    public static readonly PdfString CFKey = (PdfString)"CF"u8;           // encryption crypt filter dictionary
    public static readonly PdfString CfmKey = (PdfString)"CFM"u8;         // crypt filter method (e.g., /AESV2)
    public static readonly PdfString AuthEventKey = (PdfString)"AuthEvent"u8; // crypt filter authentication event
    public static readonly PdfString EmbeddedFileKey = (PdfString)"EmbeddedFile"u8; // embedded file stream type
    public static readonly PdfString MetadataKey = (PdfString)"Metadata"u8; // metadata stream type

    // Image/XObject specific
    public static readonly PdfString DecodeKey = (PdfString)"Decode"u8;
    public static readonly PdfString DecodeParmsKey = (PdfString)"DecodeParms"u8;
    public static readonly PdfString PredictorKey = (PdfString)"Predictor"u8;
    public static readonly PdfString ColorsKey = (PdfString)"Colors"u8;
    public static readonly PdfString ColumnsKey = (PdfString)"Columns"u8;
    public static readonly PdfString KKey = (PdfString)"K"u8;
    public static readonly PdfString EndOfLineKey = (PdfString)"EndOfLine"u8;
    public static readonly PdfString EncodedByteAlignKey = (PdfString)"EncodedByteAlign"u8;
    public static readonly PdfString RowsKey = (PdfString)"Rows"u8;
    public static readonly PdfString EndOfBlockKey = (PdfString)"EndOfBlock"u8;
    public static readonly PdfString BlackIs1Key = (PdfString)"BlackIs1"u8;
    public static readonly PdfString DamagedRowsBeforeErrorKey = (PdfString)"DamagedRowsBeforeError"u8;
    public static readonly PdfString EarlyChangeKey = (PdfString)"EarlyChange"u8;
    public static readonly PdfString ColorTransformKey = (PdfString)"ColorTransform"u8;
    public static readonly PdfString NameKey = (PdfString)"Name"u8;
    public static readonly PdfString Jbig2GlobalsKey = (PdfString)"JBIG2Globals"u8;

    // Font-related Dictionary Keys
    public static readonly PdfString FontKey = (PdfString)"Font"u8;
    public static readonly PdfString BaseFontKey = (PdfString)"BaseFont"u8;
    public static readonly PdfString SubtypeKey = (PdfString)"Subtype"u8;
    public static readonly PdfString EncodingKey = (PdfString)"Encoding"u8;
    public static readonly PdfString BaseEncodingKey = (PdfString)"BaseEncoding"u8;
    public static readonly PdfString DifferencesKey = (PdfString)"Differences"u8;
    public static readonly PdfString FirstCharKey = (PdfString)"FirstChar"u8;
    public static readonly PdfString LastCharKey = (PdfString)"LastChar"u8;
    public static readonly PdfString WidthsKey = (PdfString)"Widths"u8;
    public static readonly PdfString FontDescriptorKey = (PdfString)"FontDescriptor"u8;
    public static readonly PdfString FontFileKey = (PdfString)"FontFile"u8;
    public static readonly PdfString FontFile2Key = (PdfString)"FontFile2"u8;
    public static readonly PdfString FontFile3Key = (PdfString)"FontFile3"u8;
    public static readonly PdfString FontNameKey = (PdfString)"FontName"u8;
    public static readonly PdfString FlagsKey = (PdfString)"Flags"u8;
    public static readonly PdfString FieldFlagsKey = (PdfString)"Ff"u8;
    public static readonly PdfString FontBBoxKey = (PdfString)"FontBBox"u8;
    public static readonly PdfString ItalicAngleKey = (PdfString)"ItalicAngle"u8;
    public static readonly PdfString AscentKey = (PdfString)"Ascent"u8;
    public static readonly PdfString DescentKey = (PdfString)"Descent"u8;
    public static readonly PdfString CapHeightKey = (PdfString)"CapHeight"u8;
    public static readonly PdfString XHeightKey = (PdfString)"XHeight"u8;
    public static readonly PdfString StemVKey = (PdfString)"StemV"u8;
    public static readonly PdfString StemHKey = (PdfString)"StemH"u8;
    public static readonly PdfString AvgWidthKey = (PdfString)"AvgWidth"u8;
    public static readonly PdfString MaxWidthKey = (PdfString)"MaxWidth"u8;
    public static readonly PdfString MissingWidthKey = (PdfString)"MissingWidth"u8;
    public static readonly PdfString FontFamilyKey = (PdfString)"FontFamily"u8;     // PDF 1.5+
    public static readonly PdfString FontStretchKey = (PdfString)"FontStretch"u8;   // Name: UltraCondensed..UltraExpanded
    public static readonly PdfString FontWeightKey = (PdfString)"FontWeight"u8;     // 100..900
    public static readonly PdfString LeadingKey = (PdfString)"Leading"u8;           // Preferred line height
    public static readonly PdfString CharSetKey = (PdfString)"CharSet"u8;           // Glyph names present (string)
    public static readonly PdfString StemSnapHKey = (PdfString)"StemSnapH"u8;       // Array of stem widths (horizontal)
    public static readonly PdfString StemSnapVKey = (PdfString)"StemSnapV"u8;       // Array of stem widths (vertical)
    public static readonly PdfString PanoseKey = (PdfString)"Panose"u8;             // 12-byte classification
    public static readonly PdfString CharProcsKey = (PdfString)"CharProcs"u8;
    public static readonly PdfString FontMatrixKey = (PdfString)"FontMatrix"u8;
    public static readonly PdfString ToUnicodeKey = (PdfString)"ToUnicode"u8;
    public static readonly PdfString CidSystemInfoKey = (PdfString)"CIDSystemInfo"u8;
    public static readonly PdfString RegistryKey = (PdfString)"Registry"u8;
    public static readonly PdfString OrderingKey = (PdfString)"Ordering"u8;
    public static readonly PdfString SupplementKey = (PdfString)"Supplement"u8;
    public static readonly PdfString DWKey = (PdfString)"DW"u8;
    public static readonly PdfString WKey = (PdfString)"W"u8;
    public static readonly PdfString DW2Key = (PdfString)"DW2"u8;
    public static readonly PdfString W2Key = (PdfString)"W2"u8;
    public static readonly PdfString DescendantFontsKey = (PdfString)"DescendantFonts"u8;
    public static readonly PdfString CidToGidMapKey = (PdfString)"CIDToGIDMap"u8;
    public static readonly PdfString CMapNameKey = (PdfString)"CMapName"u8;
    public static readonly PdfString WModeKey = (PdfString)"WMode"u8;
    public static readonly PdfString UseCMapKey = (PdfString)"UseCMap"u8;
    public static readonly PdfString Length1 = (PdfString)"Length1"u8;
    public static readonly PdfString Length2 = (PdfString)"Length2"u8;
    public static readonly PdfString Length3 = (PdfString)"Length3"u8;

    // CID Font Encodings (CMaps)
    public static readonly PdfString IdentityKey = (PdfString)"Identity";      // Identity CMap for CID fonts

    public static readonly PdfString NewWindowKey = (PdfString)"NewWindow"u8; // GoToRemote action window flag

    // Graphics State Dictionary Keys
    public static readonly PdfString LineWidthKey = (PdfString)"LW"u8;
    public static readonly PdfString LineCapKey = (PdfString)"LC"u8;
    public static readonly PdfString LineJoinKey = (PdfString)"LJ"u8;
    public static readonly PdfString MiterLimitKey = (PdfString)"ML"u8;
    public static readonly PdfString DashPatternKey = (PdfString)"D"u8;
    public static readonly PdfString StrokeAlphaKey = (PdfString)"CA"u8;
    public static readonly PdfString FillAlphaKey = (PdfString)"ca"u8;
    public static readonly PdfString BlendModeKey = (PdfString)"BM"u8;
    public static readonly PdfString MatrixKey = (PdfString)"Matrix"u8;
    public static readonly PdfString CTMKey = (PdfString)"CTM"u8;
    public static readonly PdfString AlphaIsShapeKey = (PdfString)"AIS"u8;

    // Resource Dictionary Keys
    public static readonly PdfString ColorSpaceKey = (PdfString)"ColorSpace"u8;
    public static readonly PdfString ExtGStateKey = (PdfString)"ExtGState"u8;
    public static readonly PdfString XObjectKey = (PdfString)"XObject"u8;
    public static readonly PdfString ShadingKey = (PdfString)"Shading"u8;

    // DeviceN Attributes Dictionary Keys
    public static readonly PdfString ColorantsKey = (PdfString)"Colorants"u8;
    public static readonly PdfString ProcessKey = (PdfString)"Process"u8;
    public static readonly PdfString ComponentsKey = (PdfString)"Components"u8;
    public static readonly PdfString MixingHintsKey = (PdfString)"MixingHints"u8;
    public static readonly PdfString SoliditiesKey = (PdfString)"Solidities"u8;
    public static readonly PdfString PrintingOrderKey = (PdfString)"PrintingOrder"u8;
    public static readonly PdfString DotGainKey = (PdfString)"DotGain"u8;

    // XObject Dictionary Keys
    public static readonly PdfString WidthKey = (PdfString)"Width"u8;
    public static readonly PdfString HeightKey = (PdfString)"Height"u8;
    public static readonly PdfString BitsPerComponentKey = (PdfString)"BitsPerComponent"u8;
    public static readonly PdfString BBoxKey = (PdfString)"BBox"u8;
    public static readonly PdfString ImageMaskKey = (PdfString)"ImageMask"u8;
    public static readonly PdfString MaskKey = (PdfString)"Mask"u8;
    public static readonly PdfString InterpolateKey = (PdfString)"Interpolate"u8;
    public static readonly PdfString IntentKey = (PdfString)"Intent"u8;
    public static readonly PdfString MatteKey = (PdfString)"Matte"u8; // Soft mask image dematting color components
    public static readonly PdfString SoftMaskInDataKey = (PdfString)"SMaskInData"u8; // JPX opacity channel handling, 0..2

    // Shading Dictionary Keys
    public static readonly PdfString ShadingTypeKey = (PdfString)"ShadingType"u8; // 1..7
    public static readonly PdfString CoordsKey = (PdfString)"Coords"u8;           // coordinates array
    public static readonly PdfString C0Key = (PdfString)"C0"u8;                   // starting color components
    public static readonly PdfString C1Key = (PdfString)"C1"u8;                   // ending color components
    public static readonly PdfString FunctionKey = (PdfString)"Function"u8;       // function for color
    public static readonly PdfString DomainKey = (PdfString)"Domain"u8;           // optional domain for input variable
    public static readonly PdfString FunctionTypeKey = (PdfString)"FunctionType"u8; // function dictionaries only
    public static readonly PdfString FnNKey = (PdfString)"N"u8;                   // exponent for function type 2 (distinct from object-stream /N)
    public static readonly PdfString FunctionsKey = (PdfString)"Functions"u8;     // stitching function sub-functions
    public static readonly PdfString BoundsKey = (PdfString)"Bounds"u8;           // stitching function bounds
    public static readonly PdfString EncodeKey = (PdfString)"Encode"u8;           // stitching function encode array
    public static readonly PdfString ExtendKey = (PdfString)"Extend"u8;           // extend flags for shadings
    public static readonly PdfString BitsPerCoordinateKey = (PdfString)"BitsPerCoordinate"u8; // mesh shading
    public static readonly PdfString BitsPerFlagKey = (PdfString)"BitsPerFlag"u8;             // mesh shading
    public static readonly PdfString VerticesPerRowKey = (PdfString)"VerticesPerRow"u8;
    public static readonly PdfString AntiAliasKey = (PdfString)"AntiAlias"u8;                 // mesh shading anti-aliasing flag
    public static readonly PdfString BackgroundKey = (PdfString)"Background"u8;               // mesh shading background color

    // XObject Subtypes
    public static readonly PdfString ImageSubtype = (PdfString)"Image"u8;

    // Extended Graphics State Dictionary Keys (transparency)
    public static readonly PdfString SoftMaskKey = (PdfString)"SMask"u8;
    public static readonly PdfString GroupKey = (PdfString)"Group"u8;
    public static readonly PdfString KnockoutKey = (PdfString)"TK"u8;
    public static readonly PdfString OverprintModeKey = (PdfString)"OPM"u8;
    public static readonly PdfString OverprintStrokeKey = (PdfString)"OP"u8;
    public static readonly PdfString OverprintFillKey = (PdfString)"op"u8;
    public static readonly PdfString StateIntentKey = (PdfString)"RI"u8;
    public static readonly PdfString UseBlackPtCompKey = (PdfString)"UseBlackPtComp"u8;
    public static readonly PdfString GroupSubtypeKey = (PdfString)"S"u8;
    public static readonly PdfString GroupColorSpaceKey = (PdfString)"CS"u8;
    public static readonly PdfString GroupIsolatedKey = (PdfString)"I"u8;
    public static readonly PdfString GroupKnockoutKey = (PdfString)"K"u8;

    // Soft Mask Dictionary Keys
    public static readonly PdfString SoftMaskSubtypeKey = (PdfString)"S"u8;
    public static readonly PdfString SoftMaskGroupKey = (PdfString)"G"u8;
    public static readonly PdfString SoftMaskBCKey = (PdfString)"BC"u8;
    public static readonly PdfString TransferFunctionKey = (PdfString)"TR"u8;
    public static readonly PdfString TransferFunction2Key = (PdfString)"TR2"u8;

    // Object Stream Dictionary Keys
    public static readonly PdfString NKey = (PdfString)"N"u8; // object stream key; do not use for functions
    public static readonly PdfString FirstKey = (PdfString)"First"u8;

    // Cross-Reference Stream Dictionary Keys (PDF 1.5+)
    public static readonly PdfString XRefKey = (PdfString)"XRef"u8;
    public static readonly PdfString XRefStmKey = (PdfString)"XRefStm"u8; // Trailer key of a hybrid-reference file, pointing at the stream that indexes its compressed objects
    public static readonly PdfString IndexKey = (PdfString)"Index"u8;
    public static readonly PdfString PrevKey = (PdfString)"Prev"u8;
    public static readonly PdfString SizeKey = (PdfString)"Size"u8;
    public static readonly PdfString InfoKey = (PdfString)"Info"u8;
    public static readonly PdfString EncryptKey = (PdfString)"Encrypt"u8; // Trailer encryption dictionary reference key
    public static readonly PdfString IdKey = (PdfString)"ID"u8;           // Trailer file identifier array key

    // Named Destinations
    public static readonly PdfString DestsKey = (PdfString)"Dests"u8;     // Catalog named destinations dictionary
    public static readonly PdfString NamesKey = (PdfString)"Names"u8;     // Catalog name dictionary

    // PDF Special Values
    public static readonly PdfString NoneValue = (PdfString)"None"u8;
    public static readonly PdfString DefaultValue = (PdfString)"Default"u8;

    // Color/ICC and CIE /Lab related keys
    public static readonly PdfString AlternateKey = (PdfString)"Alternate"u8;
    public static readonly PdfString WhitePointKey = (PdfString)"WhitePoint"u8;
    public static readonly PdfString GammaKey = (PdfString)"Gamma"u8;
    public static readonly PdfString BlackPointKey = (PdfString)"BlackPoint"u8;
    public static readonly PdfString RangeKey = (PdfString)"Range"u8; // /Lab range specification
    public static readonly PdfString OutputIntentsKey = (PdfString)"OutputIntents"u8;        // Catalog or page array of output intents
    public static readonly PdfString DestOutputProfileKey = (PdfString)"DestOutputProfile"u8; // Output intent profile stream
    public static readonly PdfString OutputIntentSubtypeKey = (PdfString)"S"u8;               // Output intent subtype
    public static readonly PdfString OutputConditionKey = (PdfString)"OutputCondition"u8;
    public static readonly PdfString OutputConditionIdentifierKey = (PdfString)"OutputConditionIdentifier"u8;
    public static readonly PdfString RegistryNameKey = (PdfString)"RegistryName"u8;
    public static readonly PdfString OutputIntentInfoKey = (PdfString)"Info"u8;               // Output intent text string, unlike the trailer /Info dictionary
    public static readonly PdfString DestOutputProfileRefKey = (PdfString)"DestOutputProfileRef"u8; // Output intent referenced ICC profile information (PDF 2.0)
    public static readonly PdfString ColorantTableKey = (PdfString)"ColorantTable"u8;
    public static readonly PdfString ICCVersionKey = (PdfString)"ICCVersion"u8;
    public static readonly PdfString ProfileCSKey = (PdfString)"ProfileCS"u8;
    public static readonly PdfString ProfileNameKey = (PdfString)"ProfileName"u8;
    public static readonly PdfString URLsKey = (PdfString)"URLs"u8;
    public static readonly PdfString DefaultCMYKKey = (PdfString)"DefaultCMYK"u8;            // Page resource default CMYK color space
    public static readonly PdfString DefaultGrayKey = (PdfString)"DefaultGray"u8;            // Page resource default Gray color space (PDF 1.5+)
    public static readonly PdfString DefaultRGBKey = (PdfString)"DefaultRGB"u8;              // Page resource default RGB color space (PDF 1.5+)

    // Pattern-related Dictionary Keys
    public static readonly PdfString PatternKey = (PdfString)"Pattern"u8; // Pattern resources dictionary key
    public static readonly PdfString PatternTypeKey = (PdfString)"PatternType"u8; // Pattern dictionary key
    public static readonly PdfString PaintTypeKey = (PdfString)"PaintType"u8; // Tiling pattern paint type (1 colored, 2 uncolored)
    public static readonly PdfString TilingTypeKey = (PdfString)"TilingType"u8; // Tiling pattern tiling type (1 constant spacing, etc.)
    public static readonly PdfString XStepKey = (PdfString)"XStep"u8; // Tiling pattern horizontal step
    public static readonly PdfString YStepKey = (PdfString)"YStep"u8; // Tiling pattern vertical step

    // Function related
    public static readonly PdfString BitsPerSampleKey = (PdfString)"BitsPerSample"u8; // Function type 0 sampled function BPS

    // Annotation-related Dictionary Keys
    public static readonly PdfString AnnotsKey = (PdfString)"Annots"u8;               // Page annotations array
    public static readonly PdfString RectKey = (PdfString)"Rect"u8;                   // Annotation rectangle
    public static readonly PdfString ModificationDateKey = (PdfString)"M"u8;          // Modification date
    public static readonly PdfString AppearanceKey = (PdfString)"AP"u8;               // Appearance dictionary
    public static readonly PdfString AppearanceStateKey = (PdfString)"AS"u8;          // Appearance state
    public static readonly PdfString RolloverKey = (PdfString)"R"u8;                  // Rollover appearance state
    public static readonly PdfString DownKey = (PdfString)"D"u8;                      // Down appearance state
    public static readonly PdfString BorderStyleKey = (PdfString)"BS"u8;              // Border style dictionary
    public static readonly PdfString ColorKey = (PdfString)"C"u8;                     // Color array
    public static readonly PdfString StructParentKey = (PdfString)"StructParent"u8;   // Structural parent
    public static readonly PdfString OptionalContentKey = (PdfString)"OC"u8;          // Optional content
    public static readonly PdfString OptionalContentGroupsKey = (PdfString)"OCGs"u8;  // Optional content groups
    public static readonly PdfString VisibilityPolicyKey = (PdfString)"P"u8;           // Visibility policy
    public static readonly PdfString VisibilityExpressionKey = (PdfString)"VE"u8;      // Visibility expression (OCMD)
    public static readonly PdfString PropertiesKey = (PdfString)"Properties"u8;        // Properties subdictionary
    public static readonly PdfString OCPropertiesKey = (PdfString)"OCProperties"u8;    // Catalog optional content properties
    public static readonly PdfString OnKey = (PdfString)"ON"u8;                        // Default-on OCG array
    public static readonly PdfString OffKey = (PdfString)"OFF"u8;                      // Default-off OCG array
    public static readonly PdfString OrderKey = (PdfString)"Order"u8;                  // OCG presentation order array
    public static readonly PdfString DefaultConfigKey = (PdfString)"D"u8;              // Default OC configuration dictionary
    public static readonly PdfString ActualTextKey = (PdfString)"ActualText"u8;        // Replacement text for marked content
    public static readonly PdfString LangKey = (PdfString)"Lang"u8;                    // Language tag for marked content
    public static readonly PdfString MCIDKey = (PdfString)"MCID"u8;                    // Marked content identifier

    // Border style dictionary keys
    public static readonly PdfString SKey = (PdfString)"S"u8;                         // Style (also used for action subtype)
    public static readonly PdfString DashArrayKey = (PdfString)"D"u8;                 // Dash array (reuses "D")

    // Border effect dictionary keys
    public static readonly PdfString BorderEffectKey = (PdfString)"BE"u8;             // Border effect dictionary
    public static readonly PdfString IntensityKey = (PdfString)"I"u8;                 // Border effect intensity (0–2)

    // Text Annotation specific keys
    public static readonly PdfString OpenKey = (PdfString)"Open"u8;                   // Text annotation open state
    public static readonly PdfString StateModelKey = (PdfString)"StateModel"u8;       // Annotation state model
    public static readonly PdfString StateKey = (PdfString)"State"u8;                 // Annotation state

    // Caret Annotation specific keys
    public static readonly PdfString SymbolKey = (PdfString)"Sy"u8;                   // Caret symbol type (P = paragraph, None = plain)
    public static readonly PdfString RectDifferencesKey = (PdfString)"RD"u8;          // Rectangle differences [left top right bottom] inset from /Rect

    // Ink Annotation specific keys
    public static readonly PdfString InkListKey = (PdfString)"InkList"u8;             // Ink annotation path list
    public static readonly PdfString BorderKey = (PdfString)"Border"u8;               // Annotation border style

    // Circle/Square Annotation specific keys
    public static readonly PdfString InteriorColorKey = (PdfString)"IC"u8;            // Interior color for circle/square annotations

    // Line Annotation specific keys
    public static readonly PdfString LKey = (PdfString)"L"u8;                         // Line coordinates [x1, y1, x2, y2]
    public static readonly PdfString LineEndingKey = (PdfString)"LE"u8;               // Line ending styles array
    public static readonly PdfString LeaderLineKey = (PdfString)"LL"u8;               // Leader line length
    public static readonly PdfString LeaderLineExtensionKey = (PdfString)"LLE"u8;     // Leader line extension
    public static readonly PdfString LeaderLineOffsetKey = (PdfString)"LLO"u8;        // Leader line offset
    public static readonly PdfString CaptionKey = (PdfString)"Cap"u8;                 // Caption flag

    // Free text annotation specific keys
    public static readonly PdfString CLKey = (PdfString)"CL"u8;                       // Callout line [x1 y1 x2 y2] or [x1 y1 x2 y2 x3 y3]
    public static readonly PdfString CalloutLineEndingKey = (PdfString)"LE"u8;        // Callout line ending style name
    public static readonly PdfString DSKey = (PdfString)"DS"u8;                       // Default style string
    public static readonly PdfString CaptionPositionKey = (PdfString)"CP"u8;          // Caption position
    public static readonly PdfString MeasureKey = (PdfString)"Measure"u8;             // Measure dictionary
    public static readonly PdfString CaptionOffsetKey = (PdfString)"CO"u8;            // Caption offset

    // Polygon/PolyLine Annotation specific keys
    public static readonly PdfString VerticesKey = (PdfString)"Vertices"u8;           // Polygon/PolyLine vertices array
    public static readonly PdfString PathKey = (PdfString)"Path"u8;                   // Ink/Polygon/PolyLine path operator array

    // Text markup annotation keys
    public static readonly PdfString QuadPointsKey = (PdfString)"QuadPoints"u8;       // Text markup quadrilaterals array

    // Redaction annotation keys
    public static readonly PdfString ROKey = (PdfString)"RO"u8;                       // Redaction overlay appearance form
    public static readonly PdfString OverlayTextKey = (PdfString)"OverlayText"u8;     // Redaction overlay text
    public static readonly PdfString RepeatKey = (PdfString)"Repeat"u8;               // Redaction overlay text repeat flag

    // Annotation popup and metadata keys
    public static readonly PdfString TitleKey = (PdfString)"T"u8;                     // Annotation title/author
    public static readonly PdfString AnnotationNameKey = (PdfString)"NM"u8;           // Annotation name, unique on its page
    public static readonly PdfString SubjectKey = (PdfString)"Subj"u8;               // Annotation subject
    public static readonly PdfString RichContentsKey = (PdfString)"RC"u8;            // Annotation rich text contents
    public static readonly PdfString CreationDateKey = (PdfString)"CreationDate"u8;  // Annotation creation date
    public static readonly PdfString PopupKey = (PdfString)"Popup"u8;                // Reference to popup annotation
    public static readonly PdfString InReplyToKey = (PdfString)"IRT"u8;              // Annotation reply reference
    public static readonly PdfString ReplyTypeKey = (PdfString)"RT"u8;               // Annotation reply type
    public static readonly PdfString ITKey = (PdfString)"IT"u8;                      // Markup annotation intent

    // File attachment / filespec keys
    public static readonly PdfString FSKey = (PdfString)"FS"u8;                      // File specification dictionary key (for file attachment annotations)
    public static readonly PdfString EFKey = (PdfString)"EF"u8;                      // Embedded file dictionary key inside a filespec
    public static readonly PdfString UFKey = (PdfString)"UF"u8;                      // Unicode file name key inside filespec
    public static readonly PdfString FileSystemKey = (PdfString)"FS"u8;              // File system of a file specification dictionary
    public static readonly PdfString DosKey = (PdfString)"DOS"u8;                    // DOS file name inside filespec (deprecated)
    public static readonly PdfString MacKey = (PdfString)"Mac"u8;                    // Mac OS file name inside filespec (deprecated)
    public static readonly PdfString UnixKey = (PdfString)"Unix"u8;                  // UNIX file name inside filespec (deprecated)
    public static readonly PdfString VolatileKey = (PdfString)"V"u8;                 // Volatile flag of a file specification
    public static readonly PdfString RelatedFilesKey = (PdfString)"RF"u8;            // Related files arrays inside filespec
    public static readonly PdfString EncryptedPayloadKey = (PdfString)"EP"u8;        // Encrypted payload dictionary inside filespec
    public static readonly PdfString ThumbnailKey = (PdfString)"Thumb"u8;            // Thumbnail image
    public static readonly PdfString EmbeddedFilesKey = (PdfString)"EmbeddedFiles"u8; // Name tree of document-level embedded files
    public static readonly PdfString AssociatedFileRelationshipKey = (PdfString)"AFRelationship"u8;
    public static readonly PdfString ParamsKey = (PdfString)"Params"u8;              // Embedded file parameter dictionary
    public static readonly PdfString ModDateKey = (PdfString)"ModDate"u8;            // Modification date of an embedded file
    public static readonly PdfString CheckSumKey = (PdfString)"CheckSum"u8;          // MD5 checksum of an embedded file
    public static readonly PdfString VersionKey = (PdfString)"Version"u8;            // Version of an encrypted payload's crypt filter
    public static readonly PdfString FKey = (PdfString)"F"u8;                        // File name key inside filespec

    // Link annotation specific keys
    public static readonly PdfString AKey = (PdfString)"A"u8;                         // Action dictionary
    public static readonly PdfString DestKey = (PdfString)"Dest"u8;                   // Destination (for link annotations)
    public static readonly PdfString DKey = (PdfString)"D"u8;                         // Destination (for GoTo actions)
    public static readonly PdfString HighlightModeKey = (PdfString)"H"u8;             // Highlight mode
    public static readonly PdfString PAKey = (PdfString)"PA"u8;                       // URI action dictionary
    public static readonly PdfString URIKey = (PdfString)"URI"u8;                     // URI string
    public static readonly PdfString NextKey = (PdfString)"Next"u8;                   // Next action
    public static readonly PdfString IsMapKey = (PdfString)"IsMap"u8;                 // URI action IsMap flag
    public static readonly PdfString StructureDestinationKey = (PdfString)"SD"u8;     // Structure destination (GoTo and GoToR actions, PDF 2.0)
    public static readonly PdfString NamedActionNameKey = (PdfString)"N"u8;           // Name of a named action
    public static readonly PdfString OptionalContentStateKey = (PdfString)"State"u8;  // Set-OCG-state action array, unlike the annotation /State text string
    public static readonly PdfString PreserveRBKey = (PdfString)"PreserveRB"u8;       // Set-OCG-state action radio-button flag
    public static readonly PdfString OpenActionKey = (PdfString)"OpenAction"u8;       // Catalog destination or action performed on open
    public static readonly PdfString EmbeddedTargetKey = (PdfString)"T"u8;            // Target dictionary of an embedded go-to action, and the next one inside it
    public static readonly PdfString TargetRelationshipKey = (PdfString)"R"u8;        // Target dictionary relationship (P or C)
    public static readonly PdfString TargetFileNameKey = (PdfString)"N"u8;            // Target dictionary EmbeddedFiles name
    public static readonly PdfString TargetPageKey = (PdfString)"P"u8;                // Target dictionary page index or named destination
    public static readonly PdfString TargetAnnotationKey = (PdfString)"A"u8;          // Target dictionary annotation index or /NM
    public static readonly PdfString WindowsLaunchKey = (PdfString)"Win"u8;           // Launch action Windows parameters
    public static readonly PdfString LaunchDirectoryKey = (PdfString)"D"u8;           // Windows launch default directory
    public static readonly PdfString LaunchOperationKey = (PdfString)"O"u8;           // Windows launch operation (open or print)
    public static readonly PdfString LaunchParametersKey = (PdfString)"P"u8;          // Windows launch application parameters
    public static readonly PdfString ThreadActionThreadKey = (PdfString)"D"u8;        // Thread action thread (reference, index or title)
    public static readonly PdfString ThreadActionBeadKey = (PdfString)"B"u8;          // Thread action bead (reference or index)
    public static readonly PdfString HideTargetKey = (PdfString)"T"u8;                // Hide action targets (annotation, field name or array)
    public static readonly PdfString HideKey = (PdfString)"H"u8;                      // Hide action flag (hide or show)

    // Form field and widget annotation keys
    public static readonly PdfString AcroFormKey = (PdfString)"AcroForm"u8;           // Catalog AcroForm dictionary
    public static readonly PdfString FieldsKey = (PdfString)"Fields"u8;               // Form fields array
    public static readonly PdfString FieldTypeKey = (PdfString)"FT"u8;                // Field type
    public static readonly PdfString PartialFieldNameKey = (PdfString)"T"u8;          // Partial field name
    public static readonly PdfString AlternateFieldNameKey = (PdfString)"TU"u8;       // Alternate field name for the user interface
    public static readonly PdfString MappingFieldNameKey = (PdfString)"TM"u8;         // Mapping field name for export
    public static readonly PdfString ValueKey = (PdfString)"V"u8;                     // Field value (reuses "V")
    public static readonly PdfString DefaultValueKey = (PdfString)"DV"u8;             // Default field value
    public static readonly PdfString RichValueKey = (PdfString)"RV"u8;               // Text field rich text value
    public static readonly PdfString QuadKey = (PdfString)"Q"u8;                      // Quadding/alignment (0=left, 1=center, 2=right)
    public static readonly PdfString DefaultAppearanceKey = (PdfString)"DA"u8;        // Default appearance string
    public static readonly PdfString DRKey = (PdfString)"DR"u8;                       // Interactive form default resources
    public static readonly PdfString NeedAppearancesKey = (PdfString)"NeedAppearances"u8; // Interactive form need appearances flag
    public static readonly PdfString MaxLenKey = (PdfString)"MaxLen"u8;               // Maximum length for text field
    public static readonly PdfString OptKey = (PdfString)"Opt"u8;                     // Options array for choice fields
    public static readonly PdfString TopIndexKey = (PdfString)"TI"u8;                 // Top index for list box
    public static readonly PdfString IndicesKey = (PdfString)"I"u8;                   // Selected indices for list box
    public static readonly PdfString AppearanceCharacteristicsKey = (PdfString)"MK"u8; // Appearance characteristics dictionary
    public static readonly PdfString WidgetRotationKey = (PdfString)"R"u8;            // Rotation of a widget
    public static readonly PdfString BCKey = (PdfString)"BC"u8;                       // Border color of a widget
    public static readonly PdfString BGKey = (PdfString)"BG"u8;                       // Background color of a widget
    public static readonly PdfString CAKey = (PdfString)"CA"u8;                       // Normal caption of a widget
    public static readonly PdfString RolloverCaptionKey = (PdfString)"RC"u8;          // Rollover caption of a push button
    public static readonly PdfString ACKey = (PdfString)"AC"u8;                       // Down caption of a push button
    public static readonly PdfString NormalIconKey = (PdfString)"I"u8;                // Normal icon of a push button
    public static readonly PdfString RolloverIconKey = (PdfString)"RI"u8;             // Rollover icon of a push button
    public static readonly PdfString IXKey = (PdfString)"IX"u8;                       // Down icon of a push button
    public static readonly PdfString IFKey = (PdfString)"IF"u8;                       // Icon fit dictionary of a push button
    public static readonly PdfString TPKey = (PdfString)"TP"u8;                       // Position of the caption relative to the icon
    public static readonly PdfString SWKey = (PdfString)"SW"u8;                       // When an icon is scaled
    public static readonly PdfString IconScaleTypeKey = (PdfString)"S"u8;             // How an icon is scaled
    public static readonly PdfString IconPositionKey = (PdfString)"A"u8;              // Fractions of the space left of and below an icon
    public static readonly PdfString FBKey = (PdfString)"FB"u8;                       // Whether an icon ignores the border width

    // Signature dictionary keys
    public static readonly PdfString SubFilterKey = (PdfString)"SubFilter"u8;                     // Encoding of the signature value
    public static readonly PdfString CertificatesKey = (PdfString)"Cert"u8;                       // Certificate chain, one string or an array
    public static readonly PdfString ByteRangeKey = (PdfString)"ByteRange"u8;                     // Signed parts of the file
    public static readonly PdfString SignatureReferencesKey = (PdfString)"Reference"u8;           // Signature reference dictionaries
    public static readonly PdfString SignatureChangesKey = (PdfString)"Changes"u8;                // Changes since the previous signature
    public static readonly PdfString LocationKey = (PdfString)"Location"u8;                       // Location of the signing
    public static readonly PdfString ReasonKey = (PdfString)"Reason"u8;                           // Reason for the signing
    public static readonly PdfString ContactInformationKey = (PdfString)"ContactInfo"u8;          // Contact information of the signer
    public static readonly PdfString AuthenticationTimeKey = (PdfString)"Prop_AuthTime"u8;        // Seconds since the signer was authenticated
    public static readonly PdfString AuthenticationTypeKey = (PdfString)"Prop_AuthType"u8;        // How the signer was authenticated
    public static readonly PdfString TransformMethodKey = (PdfString)"TransformMethod"u8;         // Transform method of a signature reference
    public static readonly PdfString TransformParametersKey = (PdfString)"TransformParams"u8;     // Transform parameters of a signature reference
    public static readonly PdfString DigestMethodKey = (PdfString)"DigestMethod"u8;               // Digest algorithm of a signature reference
    public static readonly PdfString SignatureReferenceDataKey = (PdfString)"Data"u8;             // Object a signature reference applies to
    public static readonly PdfString FieldModificationActionKey = (PdfString)"Action"u8;          // Which fields a FieldMDP transform locks

    // Structure tree keys
    public static readonly PdfString StructTreeRootKey = (PdfString)"StructTreeRoot"u8;
    public static readonly PdfString PgKey = (PdfString)"Pg"u8;                           // Page reference in structure element
    public static readonly PdfString AltKey = (PdfString)"Alt"u8;                         // Alternative text in structure element
    public static readonly PdfString ExpandedFormKey = (PdfString)"E"u8;                  // Expanded form of abbreviation in structure element
    public static readonly PdfString AttachedKey = (PdfString)"Attached"u8;               // Page edges an artifact is attached to
    public static readonly PdfString ParentTreeKey = (PdfString)"ParentTree"u8;           // Number tree mapping structural parent keys to structure elements
    public static readonly PdfString IdTreeKey = (PdfString)"IDTree"u8;                   // Name tree mapping element identifiers to structure elements
    public static readonly PdfString StructParentsKey = (PdfString)"StructParents"u8;     // Structural parent key of a content stream holding marked content
    public static readonly PdfString ParentTreeNextKeyKey = (PdfString)"ParentTreeNextKey"u8; // Next structural parent key to assign
    public static readonly PdfString RoleMapKey = (PdfString)"RoleMap"u8;                 // Maps non-standard structure types onto standard ones
    public static readonly PdfString StructureTypeKey = (PdfString)"S"u8;                 // Structure type of a structure element
    public static readonly PdfString StructureParentKey = (PdfString)"P"u8;               // Parent structure element
    public static readonly PdfString ReferencedKey = (PdfString)"Ref"u8;                  // Structure elements this element references
    public static readonly PdfString PhonemeKey = (PdfString)"Phoneme"u8;                 // Pronunciation of the element's content
    public static readonly PdfString PhoneticAlphabetKey = (PdfString)"PhoneticAlphabet"u8;
    public static readonly PdfString MarkedContentReferenceKey = (PdfString)"MCR"u8;      // /Type of a marked content reference
    public static readonly PdfString ObjectReferenceKey = (PdfString)"OBJR"u8;            // /Type of an object reference
    public static readonly PdfString StreamKey = (PdfString)"Stm"u8;                      // Content stream holding the referenced marked content
    public static readonly PdfString StreamOwnerKey = (PdfString)"StmOwn"u8;              // Object owning the content stream
    public static readonly PdfString ObjectKey = (PdfString)"Obj"u8;                      // Object a structure element refers to
    public static readonly PdfString AttributesKey = (PdfString)"A"u8;                    // Attribute objects of a structure element
    public static readonly PdfString ClassKey = (PdfString)"C"u8;                         // Attribute class names of a structure element
    public static readonly PdfString ClassMapKey = (PdfString)"ClassMap"u8;               // Maps attribute class names onto attribute objects
    public static readonly PdfString NamespaceKey = (PdfString)"NS"u8;                    // Namespace of a structure element or attribute object; name of a namespace
    public static readonly PdfString NamespacesKey = (PdfString)"Namespaces"u8;           // Namespaces used in the structure tree
    public static readonly PdfString RoleMapNamespaceKey = (PdfString)"RoleMapNS"u8;      // Maps structure types of a namespace onto another namespace
    public static readonly PdfString SchemaKey = (PdfString)"Schema"u8;                   // Schema file of a namespace
    public static readonly PdfString PronunciationLexiconKey = (PdfString)"PronunciationLexicon"u8;
    public static readonly PdfString AssociatedFilesKey = (PdfString)"AF"u8;              // Associated files (PDF 2.0)

    // Structure attribute keys
    public static readonly PdfString AttributeOwnerKey = (PdfString)"O"u8;                // Owner of an attribute object
    public static readonly PdfString UserPropertiesKey = (PdfString)"P"u8;                // User properties of a UserProperties attribute object
    public static readonly PdfString UserPropertyNameKey = (PdfString)"N"u8;
    public static readonly PdfString UserPropertyFormattedValueKey = (PdfString)"F"u8;
    public static readonly PdfString UserPropertyHiddenKey = (PdfString)"H"u8;
    public static readonly PdfString PlacementKey = (PdfString)"Placement"u8;
    public static readonly PdfString WritingModeKey = (PdfString)"WritingMode"u8;
    public static readonly PdfString BackgroundColorKey = (PdfString)"BackgroundColor"u8;
    public static readonly PdfString BorderColorKey = (PdfString)"BorderColor"u8;
    public static readonly PdfString LayoutBorderStyleKey = (PdfString)"BorderStyle"u8;
    public static readonly PdfString BorderThicknessKey = (PdfString)"BorderThickness"u8;
    public static readonly PdfString PaddingKey = (PdfString)"Padding"u8;
    public static readonly PdfString LayoutColorKey = (PdfString)"Color"u8;
    public static readonly PdfString SpaceBeforeKey = (PdfString)"SpaceBefore"u8;
    public static readonly PdfString SpaceAfterKey = (PdfString)"SpaceAfter"u8;
    public static readonly PdfString StartIndentKey = (PdfString)"StartIndent"u8;
    public static readonly PdfString EndIndentKey = (PdfString)"EndIndent"u8;
    public static readonly PdfString TextIndentKey = (PdfString)"TextIndent"u8;
    public static readonly PdfString TextAlignKey = (PdfString)"TextAlign"u8;
    public static readonly PdfString BlockAlignKey = (PdfString)"BlockAlign"u8;
    public static readonly PdfString InlineAlignKey = (PdfString)"InlineAlign"u8;
    public static readonly PdfString TableBorderStyleKey = (PdfString)"TBorderStyle"u8;
    public static readonly PdfString TablePaddingKey = (PdfString)"TPadding"u8;
    public static readonly PdfString BaselineShiftKey = (PdfString)"BaselineShift"u8;
    public static readonly PdfString LineHeightKey = (PdfString)"LineHeight"u8;
    public static readonly PdfString TextPositionKey = (PdfString)"TextPosition"u8;
    public static readonly PdfString TextDecorationColorKey = (PdfString)"TextDecorationColor"u8;
    public static readonly PdfString TextDecorationThicknessKey = (PdfString)"TextDecorationThickness"u8;
    public static readonly PdfString TextDecorationTypeKey = (PdfString)"TextDecorationType"u8;
    public static readonly PdfString RubyAlignKey = (PdfString)"RubyAlign"u8;
    public static readonly PdfString RubyPositionKey = (PdfString)"RubyPosition"u8;
    public static readonly PdfString GlyphOrientationVerticalKey = (PdfString)"GlyphOrientationVertical"u8;
    public static readonly PdfString ColumnCountKey = (PdfString)"ColumnCount"u8;
    public static readonly PdfString ColumnGapKey = (PdfString)"ColumnGap"u8;
    public static readonly PdfString ColumnWidthsKey = (PdfString)"ColumnWidths"u8;
    public static readonly PdfString ListNumberingKey = (PdfString)"ListNumbering"u8;
    public static readonly PdfString ContinuedListKey = (PdfString)"ContinuedList"u8;
    public static readonly PdfString ContinuedFromKey = (PdfString)"ContinuedFrom"u8;
    public static readonly PdfString RoleKey = (PdfString)"Role"u8;
    public static readonly PdfString CheckedKey = (PdfString)"Checked"u8;
    public static readonly PdfString CheckedLowercaseKey = (PdfString)"checked"u8;        // Deprecated in PDF 2.0
    public static readonly PdfString DescriptionKey = (PdfString)"Desc"u8;
    public static readonly PdfString RowSpanKey = (PdfString)"RowSpan"u8;
    public static readonly PdfString ColumnSpanKey = (PdfString)"ColSpan"u8;
    public static readonly PdfString HeadersKey = (PdfString)"Headers"u8;
    public static readonly PdfString ScopeKey = (PdfString)"Scope"u8;
    public static readonly PdfString SummaryKey = (PdfString)"Summary"u8;
    public static readonly PdfString ShortKey = (PdfString)"Short"u8;
    public static readonly PdfString NoteTypeKey = (PdfString)"NoteType"u8;

    // Page label number tree keys
    public static readonly PdfString PageLabelsKey = (PdfString)"PageLabels"u8;
    public static readonly PdfString NumsKey = (PdfString)"Nums"u8;
    public static readonly PdfString LimitsKey = (PdfString)"Limits"u8;
    public static readonly PdfString PrefixKey = (PdfString)"P"u8;
    public static readonly PdfString StyleKey = (PdfString)"S"u8;
    public static readonly PdfString StartKey = (PdfString)"St"u8;

    // Document information dictionary keys
    public static readonly PdfString InformationTitleKey = (PdfString)"Title"u8;
    public static readonly PdfString AuthorKey = (PdfString)"Author"u8;
    public static readonly PdfString InformationSubjectKey = (PdfString)"Subject"u8;
    public static readonly PdfString KeywordsKey = (PdfString)"Keywords"u8;
    public static readonly PdfString CreatorKey = (PdfString)"Creator"u8;
    public static readonly PdfString ProducerKey = (PdfString)"Producer"u8;
    public static readonly PdfString TrappedKey = (PdfString)"Trapped"u8;

    // Catalog keys
    public static readonly PdfString CatalogVersionKey = (PdfString)"Version"u8;          // Catalog version name
    public static readonly PdfString ExtensionsKey = (PdfString)"Extensions"u8;
    public static readonly PdfString BaseVersionKey = (PdfString)"BaseVersion"u8;
    public static readonly PdfString ExtensionLevelKey = (PdfString)"ExtensionLevel"u8;
    public static readonly PdfString UrlKey = (PdfString)"URL"u8;
    public static readonly PdfString ExtensionRevisionKey = (PdfString)"ExtensionRevision"u8;
    public static readonly PdfString MarkInfoKey = (PdfString)"MarkInfo"u8;
    public static readonly PdfString MarkedKey = (PdfString)"Marked"u8;
    public static readonly PdfString MarkInfoUserPropertiesKey = (PdfString)"UserProperties"u8; // Mark information user properties flag
    public static readonly PdfString SuspectsKey = (PdfString)"Suspects"u8;
    public static readonly PdfString UriDictionaryKey = (PdfString)"URI"u8;              // Catalog URI dictionary
    public static readonly PdfString BaseKey = (PdfString)"Base"u8;
    public static readonly PdfString PageModeKey = (PdfString)"PageMode"u8;
    public static readonly PdfString PageLayoutKey = (PdfString)"PageLayout"u8;
    public static readonly PdfString NeedsRenderingKey = (PdfString)"NeedsRendering"u8;
    public static readonly PdfString SigFlagsKey = (PdfString)"SigFlags"u8;

    // Document outline keys
    public static readonly PdfString OutlinesKey = (PdfString)"Outlines"u8;              // Catalog document outline dictionary
    public static readonly PdfString OutlineTitleKey = (PdfString)"Title"u8;             // Text displayed for an outline item
    public static readonly PdfString OutlineFlagsKey = (PdfString)"F"u8;                 // Style flags of an outline item
    public static readonly PdfString StructureElementKey = (PdfString)"SE"u8;            // Structure element an outline item refers to

    // Article thread keys
    public static readonly PdfString ThreadsKey = (PdfString)"Threads"u8;                // Catalog article threads array
    public static readonly PdfString ThreadFirstBeadKey = (PdfString)"F"u8;              // First bead of a thread
    public static readonly PdfString ThreadInformationKey = (PdfString)"I"u8;            // Thread information dictionary
    public static readonly PdfString BeadsKey = (PdfString)"B"u8;                        // Page article beads array
    public static readonly PdfString BeadThreadKey = (PdfString)"T"u8;                   // Thread a bead belongs to
    public static readonly PdfString BeadNextKey = (PdfString)"N"u8;                     // Next bead of a thread
    public static readonly PdfString BeadPreviousKey = (PdfString)"V"u8;                 // Previous bead of a thread
    public static readonly PdfString BeadPageKey = (PdfString)"P"u8;                     // Page a bead appears on
    public static readonly PdfString BeadRectangleKey = (PdfString)"R"u8;                // Rectangle of a bead

    // Optional content keys
    public static readonly PdfString OptionalContentIntentKey = (PdfString)"Intent"u8;   // Optional content intent name or array
    public static readonly PdfString UsageKey = (PdfString)"Usage"u8;
    public static readonly PdfString ConfigsKey = (PdfString)"Configs"u8;
    public static readonly PdfString BaseStateKey = (PdfString)"BaseState"u8;
    public static readonly PdfString ListModeKey = (PdfString)"ListMode"u8;
    public static readonly PdfString RBGroupsKey = (PdfString)"RBGroups"u8;
    public static readonly PdfString LockedKey = (PdfString)"Locked"u8;
    public static readonly PdfString AutoStateKey = (PdfString)"AS"u8;                   // Optional content usage application array
    public static readonly PdfString EventKey = (PdfString)"Event"u8;
    public static readonly PdfString CategoryKey = (PdfString)"Category"u8;
    public static readonly PdfString CreatorInfoKey = (PdfString)"CreatorInfo"u8;
    public static readonly PdfString LanguageKey = (PdfString)"Language"u8;
    public static readonly PdfString PreferredKey = (PdfString)"Preferred"u8;
    public static readonly PdfString ExportKey = (PdfString)"Export"u8;
    public static readonly PdfString ExportStateKey = (PdfString)"ExportState"u8;
    public static readonly PdfString ZoomKey = (PdfString)"Zoom"u8;
    public static readonly PdfString MinKey = (PdfString)"min"u8;
    public static readonly PdfString MaxKey = (PdfString)"max"u8;
    public static readonly PdfString PrintKey = (PdfString)"Print"u8;
    public static readonly PdfString PrintStateKey = (PdfString)"PrintState"u8;
    public static readonly PdfString ViewKey = (PdfString)"View"u8;
    public static readonly PdfString ViewStateKey = (PdfString)"ViewState"u8;
    public static readonly PdfString UserKey = (PdfString)"User"u8;
    public static readonly PdfString UserNameKey = (PdfString)"Name"u8;                 // Usage user name text string or array
    public static readonly PdfString PageElementKey = (PdfString)"PageElement"u8;

    // Viewport dictionary keys
    public static readonly PdfString ViewportNameKey = (PdfString)"Name"u8;             // Viewport title text string
    public static readonly PdfString PointDataKey = (PdfString)"PtData"u8;              // Point data dictionary or array

    // Measure dictionary keys
    public static readonly PdfString ScaleRatioKey = (PdfString)"R"u8;                  // Rectilinear scale ratio text
    public static readonly PdfString MeasureXKey = (PdfString)"X"u8;                    // Number formats along the x axis
    public static readonly PdfString MeasureYKey = (PdfString)"Y"u8;                    // Number formats along the y axis
    public static readonly PdfString DistanceFormatKey = (PdfString)"D"u8;              // Number formats for distance
    public static readonly PdfString AreaFormatKey = (PdfString)"A"u8;                  // Number formats for area
    public static readonly PdfString AngleFormatKey = (PdfString)"T"u8;                 // Number formats for angles
    public static readonly PdfString SlopeFormatKey = (PdfString)"S"u8;                 // Number formats for slope
    public static readonly PdfString MeasureOriginKey = (PdfString)"O"u8;               // Measuring coordinate system origin
    public static readonly PdfString YToXFactorKey = (PdfString)"CYX"u8;                // Y units to x units factor
    public static readonly PdfString CoordinateSystemKey = (PdfString)"GCS"u8;          // Geographic or projected coordinate system
    public static readonly PdfString DisplayCoordinateSystemKey = (PdfString)"DCS"u8;   // Display coordinate system
    public static readonly PdfString PreferredDisplayUnitsKey = (PdfString)"PDU"u8;     // Linear, area and angular display units
    public static readonly PdfString GeographicPointsKey = (PdfString)"GPTS"u8;         // Geographic or projected point coordinates
    public static readonly PdfString LocalPointsKey = (PdfString)"LPTS"u8;              // Unit square point coordinates
    public static readonly PdfString ProjectedCoordinateSystemMatrixKey = (PdfString)"PCSM"u8; // 12-element projection matrix

    // Number format dictionary keys
    public static readonly PdfString UnitLabelKey = (PdfString)"U"u8;                   // Unit label text
    public static readonly PdfString ConversionFactorKey = (PdfString)"C"u8;            // Conversion factor
    public static readonly PdfString FractionFormatKey = (PdfString)"F"u8;              // Fractional value display (D, F, R, T)
    public static readonly PdfString PrecisionKey = (PdfString)"D"u8;                   // Decimal precision or fraction denominator
    public static readonly PdfString FixedDenominatorKey = (PdfString)"FD"u8;           // Fraction not reduced, zeros not truncated
    public static readonly PdfString ThousandsSeparatorKey = (PdfString)"RT"u8;         // Text between orders of thousands
    public static readonly PdfString DecimalSeparatorKey = (PdfString)"RD"u8;           // Text at the decimal position
    public static readonly PdfString LabelPrefixKey = (PdfString)"PS"u8;                // Text before the unit label
    public static readonly PdfString LabelSuffixKey = (PdfString)"SS"u8;                // Text after the unit label
    public static readonly PdfString LabelPositionKey = (PdfString)"O"u8;               // Unit label position (S, P)

    // Coordinate system dictionary keys
    public static readonly PdfString EpsgKey = (PdfString)"EPSG"u8;                     // EPSG reference code
    public static readonly PdfString WellKnownTextKey = (PdfString)"WKT"u8;             // Well Known Text description

    // Point data dictionary keys
    public static readonly PdfString PointDataNamesKey = (PdfString)"Names"u8;          // Names of the point tuple members
    public static readonly PdfString PointsKey = (PdfString)"XPTS"u8;                   // Point tuples

    // Page object keys
    public static readonly PdfString ViewportsKey = (PdfString)"VP"u8;
    public static readonly PdfString LastModifiedKey = (PdfString)"LastModified"u8;
    public static readonly PdfString DurKey = (PdfString)"Dur"u8;
    public static readonly PdfString TabsKey = (PdfString)"Tabs"u8;
    public static readonly PdfString TemplateInstantiatedKey = (PdfString)"TemplateInstantiated"u8;
    public static readonly PdfString WebCaptureIdKey = (PdfString)"ID"u8;                // Page web capture identifier
    public static readonly PdfString PZKey = (PdfString)"PZ"u8;
    public static readonly PdfString UserUnitKey = (PdfString)"UserUnit"u8;
    public static readonly PdfString AdditionalActionsKey = (PdfString)"AA"u8;

    // Page additional-actions keys
    public static readonly PdfString PageOpenKey = (PdfString)"O"u8;
    public static readonly PdfString PageCloseKey = (PdfString)"C"u8;

    // Annotation additional-actions keys
    public static readonly PdfString CursorEnterKey = (PdfString)"E"u8;
    public static readonly PdfString CursorExitKey = (PdfString)"X"u8;
    public static readonly PdfString MouseDownKey = (PdfString)"D"u8;
    public static readonly PdfString MouseUpKey = (PdfString)"U"u8;
    public static readonly PdfString FocusInKey = (PdfString)"Fo"u8;
    public static readonly PdfString FocusOutKey = (PdfString)"Bl"u8;
    public static readonly PdfString AnnotationPageOpenKey = (PdfString)"PO"u8;
    public static readonly PdfString AnnotationPageCloseKey = (PdfString)"PC"u8;
    public static readonly PdfString PageVisibleKey = (PdfString)"PV"u8;
    public static readonly PdfString PageInvisibleKey = (PdfString)"PI"u8;

    // Form field additional-actions keys
    public static readonly PdfString KeystrokeKey = (PdfString)"K"u8;
    public static readonly PdfString FormatKey = (PdfString)"F"u8;
    public static readonly PdfString ValidateKey = (PdfString)"V"u8;
    public static readonly PdfString CalculateKey = (PdfString)"C"u8;
}
