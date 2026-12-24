using Xunit;

namespace PdfPixel.PostScript.Test;

public class FontOperatorTests
{
    [Theory]
    [InlineData("/F << /FontType 3 /FontMatrix [1 0 0 1 0 0] /FontBBox [0 0 1 1] /Encoding StandardEncoding /BuildGlyph {pop pop 1 0 setcharwidth} /BuildChar {pop pop 1 0 setcharwidth} >> definefont type", "dicttype")]
    [InlineData("/F << /FontType 3 /FontMatrix [1 0 0 1 0 0] /FontBBox [0 0 1 1] /Encoding StandardEncoding /BuildGlyph {pop pop 1 0 setcharwidth} /BuildChar {pop pop 1 0 setcharwidth} >> definefont pop /F findfont /FontType get", "3")]
    [InlineData("/F << /FontType 3 /FontMatrix [1 0 0 1 0 0] /FontBBox [0 0 1 1] /Encoding StandardEncoding /BuildGlyph {pop pop 1 0 setcharwidth} /BuildChar {pop pop 1 0 setcharwidth} >> definefont pop /F undefinefont /F /Font resourcestatus", "false")]
    [InlineData("/F << /FontType 3 /FontMatrix [1 0 0 1 0 0] /FontBBox [0 0 1 1] /Encoding [] /BuildGlyph {} /BuildChar {} >> definefont (F) findfont eq", "true")]
    [InlineData("true setglobal /F << /FontType 3 /FontMatrix [1 0 0 1 0 0] /FontBBox [0 0 1 1] /Encoding [] /BuildGlyph {} /BuildChar {} /N 1 >> definefont pop false setglobal /F << /FontType 3 /FontMatrix [1 0 0 1 0 0] /FontBBox [0 0 1 1] /Encoding [] /BuildGlyph {} /BuildChar {} /N 2 >> definefont pop /F findfont /N get true setglobal /F findfont /N get", "2 1")]
    [InlineData("true setglobal /F << /FontType 3 /FontMatrix [1 0 0 1 0 0] /FontBBox [0 0 1 1] /Encoding [] /BuildGlyph {} /BuildChar {} /N 1 >> definefont pop false setglobal /F << /FontType 3 /FontMatrix [1 0 0 1 0 0] /FontBBox [0 0 1 1] /Encoding [] /BuildGlyph {} /BuildChar {} /N 2 >> definefont pop /F undefinefont /F findfont /N get", "1")]
    [InlineData("/p {/F findfont} bind def /findfont {pop 5} def p", "5")]
    [InlineData("/NoSuchFont undefinefont", "")]
    [InlineData("/F << /FontType 3 /FontMatrix [1 0 0 1 0 0] /FontBBox [0 0 1 1] /Encoding StandardEncoding /BuildGlyph {pop pop 1 0 setcharwidth} /BuildChar {pop pop 1 0 setcharwidth} >> definefont pop FontDirectory /F known", "true")]
    [InlineData("FontDirectory type", "dicttype")]
    [InlineData("GlobalFontDirectory type", "dicttype")]
    [InlineData("SharedFontDirectory type", "dicttype")]
    [InlineData("FontDirectory GlobalFontDirectory eq true setglobal FontDirectory GlobalFontDirectory eq", "false true")]
    [InlineData("save true setglobal restore FontDirectory GlobalFontDirectory eq", "false")]
    [InlineData("true setglobal /F << /FontType 3 /FontMatrix [1 0 0 1 0 0] /FontBBox [0 0 1 1] /Encoding [] /BuildGlyph {} /BuildChar {} >> definefont pop false setglobal FontDirectory /F known GlobalFontDirectory /F known", "true true")]
    [InlineData("/F << /FontType 3 /FontMatrix [1 0 0 1 0 0] /FontBBox [0 0 1 1] /Encoding [] /BuildGlyph {} /BuildChar {} >> definefont pop GlobalFontDirectory /F known", "false")]
    [InlineData("save true setglobal /F << /FontType 3 /FontMatrix [1 0 0 1 0 0] /FontBBox [0 0 1 1] /Encoding [] /BuildGlyph {} /BuildChar {} >> definefont pop false setglobal restore FontDirectory /F known", "true")]
    [InlineData("FontDirectory /F << /FontType 3 /FontMatrix [1 0 0 1 0 0] /FontBBox [0 0 1 1] /Encoding [] /BuildGlyph {} /BuildChar {} >> definefont pop /F known", "true")]
    [InlineData("/F << /FontType 3 /FontMatrix [1 0 0 1 0 0] /FontBBox [0 0 1 1] /Encoding [] /BuildGlyph {} /BuildChar {} >> definefont pop /F /Font undefineresource FontDirectory /F known", "false")]
    [InlineData("save /F << /FontType 3 /FontMatrix [1 0 0 1 0 0] /FontBBox [0 0 1 1] /Encoding [] /BuildGlyph {} /BuildChar {} >> definefont pop FontDirectory /F known exch restore FontDirectory /F known", "true false")]

    [InlineData("/F << /FontType 3 /FontMatrix [1 0 0 1 0 0] /FontBBox [0 0 1 1] /Encoding StandardEncoding /BuildGlyph {pop pop 1 0 setcharwidth} /BuildChar {pop pop 1 0 setcharwidth} >> definefont 2 scalefont /FontMatrix get", "[2.0 0.0 0.0 2.0 0.0 0.0]", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("/F << /FontType 3 /FontMatrix [1 0 0 1 0 0] /FontBBox [0 0 1 1] /Encoding StandardEncoding /BuildGlyph {pop pop 1 0 setcharwidth} /BuildChar {pop pop 1 0 setcharwidth} >> definefont [2 0 0 3 0 0] makefont /FontMatrix get", "[2.0 0.0 0.0 3.0 0.0 0.0]", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("/F << /FontType 3 /FontMatrix [1 0 0 1 0 0] /FontBBox [0 0 1 1] /Encoding StandardEncoding /BuildGlyph {pop pop 1 0 setcharwidth} /BuildChar {pop pop 1 0 setcharwidth} >> definefont setfont currentfont /FontType get", "3", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("/F << /FontType 3 /FontMatrix [1 0 0 1 0 0] /FontBBox [0 0 1 1] /Encoding StandardEncoding /BuildGlyph {pop pop 1 0 setcharwidth} /BuildChar {pop pop 1 0 setcharwidth} >> definefont setfont rootfont /FontType get", "3", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("/F << /FontType 3 /FontMatrix [1 0 0 1 0 0] /FontBBox [0 0 1 1] /Encoding StandardEncoding /BuildGlyph {pop pop 1 0 setcharwidth} /BuildChar {pop pop 1 0 setcharwidth} >> definefont pop /F 2 selectfont (a) stringwidth", "2.0 0.0", Skip = PostScriptProgram.NotImplemented)]

    [InlineData("StandardEncoding 65 get", "/A")]
    [InlineData("StandardEncoding length", "256")]
    [InlineData("ISOLatin1Encoding 233 get", "/eacute")]
    [InlineData("ISOLatin1Encoding length", "256")]
    [InlineData("/StandardEncoding findencoding 65 get", "/A")]
    [InlineData("StandardEncoding 45 get ISOLatin1Encoding 45 get", "/hyphen /minus")]
    [InlineData("0 StandardEncoding {/.notdef eq {1 add} if} forall 0 ISOLatin1Encoding {/.notdef eq {1 add} if} forall", "107 51")]
    [InlineData("StandardEncoding /StandardEncoding /Encoding findresource eq ISOLatin1Encoding /ISOLatin1Encoding findencoding eq", "true true")]
    [InlineData("StandardEncoding wcheck StandardEncoding rcheck StandardEncoding gcheck", "false true true")]
    [InlineData("true setglobal (StandardEncoding) findencoding length", "256")]
    [InlineData("/E [/a] /Encoding defineresource pop /E findencoding", "[/a]")]
    [InlineData("{/NoSuchEncoding findencoding} stopped pop $error /errorname get", "/NoSuchEncoding /undefinedresource")]
    [InlineData("{/NoSuchFont findfont} stopped pop $error /errorname get", "/NoSuchFont /invalidfont")]

    [InlineData("/F << /FontType 3 /FontMatrix [1 0 0 1 0 0] /FontBBox [0 0 1 1] /Encoding StandardEncoding /BuildGlyph {pop pop 1 0 setcharwidth} /BuildChar {pop pop 1 0 setcharwidth} >> definefont setfont (ab) stringwidth", "2.0 0.0", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("/F << /FontType 3 /FontMatrix [1 0 0 1 0 0] /FontBBox [0 0 1 1] /Encoding StandardEncoding /BuildGlyph {pop pop 1 0 setcharwidth} /BuildChar {pop pop 1 0 setcharwidth} >> definefont setfont 0 0 moveto (ab) show currentpoint", "2.0 0.0", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("/F << /FontType 3 /FontMatrix [1 0 0 1 0 0] /FontBBox [0 0 1 1] /Encoding StandardEncoding /BuildGlyph {pop pop 1 0 setcharwidth} /BuildChar {pop pop 1 0 setcharwidth} >> definefont setfont 0 0 moveto 1 0 (ab) ashow currentpoint", "4.0 0.0", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("/F << /FontType 3 /FontMatrix [1 0 0 1 0 0] /FontBBox [0 0 1 1] /Encoding StandardEncoding /BuildGlyph {pop pop 1 0 setcharwidth} /BuildChar {pop pop 1 0 setcharwidth} >> definefont setfont 0 0 moveto 1 0 97 (ab) widthshow currentpoint", "3.0 0.0", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("/F << /FontType 3 /FontMatrix [1 0 0 1 0 0] /FontBBox [0 0 1 1] /Encoding StandardEncoding /BuildGlyph {pop pop 1 0 setcharwidth} /BuildChar {pop pop 1 0 setcharwidth} >> definefont setfont 0 0 moveto 1 0 97 1 0 (ab) awidthshow currentpoint", "5.0 0.0", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("/F << /FontType 3 /FontMatrix [1 0 0 1 0 0] /FontBBox [0 0 1 1] /Encoding StandardEncoding /BuildGlyph {pop pop 1 0 setcharwidth} /BuildChar {pop pop 1 0 setcharwidth} >> definefont setfont 0 0 moveto (ab) [3 4] xshow currentpoint", "7.0 0.0", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("/F << /FontType 3 /FontMatrix [1 0 0 1 0 0] /FontBBox [0 0 1 1] /Encoding StandardEncoding /BuildGlyph {pop pop 1 0 setcharwidth} /BuildChar {pop pop 1 0 setcharwidth} >> definefont setfont 0 0 moveto (ab) [3 4] yshow currentpoint", "0.0 7.0", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("/F << /FontType 3 /FontMatrix [1 0 0 1 0 0] /FontBBox [0 0 1 1] /Encoding StandardEncoding /BuildGlyph {pop pop 1 0 setcharwidth} /BuildChar {pop pop 1 0 setcharwidth} >> definefont setfont 0 0 moveto (ab) [1 2 3 4] xyshow currentpoint", "4.0 6.0", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("/F << /FontType 3 /FontMatrix [1 0 0 1 0 0] /FontBBox [0 0 1 1] /Encoding StandardEncoding /BuildGlyph {pop pop 1 0 setcharwidth} /BuildChar {pop pop 1 0 setcharwidth} >> definefont setfont 0 0 moveto /a glyphshow currentpoint", "1.0 0.0", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("/F << /FontType 3 /FontMatrix [1 0 0 1 0 0] /FontBBox [0 0 1 1] /Encoding StandardEncoding /BuildGlyph {pop pop 1 0 setcharwidth} /BuildChar {pop pop 1 0 setcharwidth} >> definefont setfont 0 {pop pop pop 1 add} (ab) cshow", "2", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("/F << /FontType 3 /FontMatrix [1 0 0 1 0 0] /FontBBox [0 0 1 1] /Encoding StandardEncoding /BuildGlyph {pop pop 1 0 setcharwidth} /BuildChar {pop pop 1 0 setcharwidth} >> definefont setfont 0 0 moveto {} (ab) kshow", "97 98", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("/F << /FontType 3 /FontMatrix [1 0 0 1 0 0] /FontBBox [0 0 1 1] /Encoding StandardEncoding /BuildGlyph {pop pop 1 0 setcharwidth} /BuildChar {pop pop 1 0 setcharwidth} >> definefont setfont 0 0 moveto (ab) false charpath currentpoint", "2.0 0.0", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("/F << /FontType 3 /FontMatrix [1 0 0 1 0 0] /FontBBox [0 0 1 1] /Encoding StandardEncoding /BuildGlyph {pop pop 1 0 0 0 1 1 setcachedevice} /BuildChar {pop pop 1 0 0 0 1 1 setcachedevice} >> definefont setfont (ab) stringwidth", "2.0 0.0", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("/F << /FontType 3 /FontMatrix [1 0 0 1 0 0] /FontBBox [0 0 1 1] /Encoding StandardEncoding /BuildGlyph {pop pop 1 0 0 0 1 1 0 1 0 0 setcachedevice2} /BuildChar {pop pop 1 0 0 0 1 1 0 1 0 0 setcachedevice2} >> definefont setfont (ab) stringwidth", "2.0 0.0", Skip = PostScriptProgram.NotImplemented)]

    [InlineData("1183615869 internaldict type", "dicttype")]
    [InlineData("1183615869 internaldict /a 5 put 1183615869 internaldict /a get", "5")]
    public void Result(string program, string operands) => Assert.Equal(operands, PostScriptProgram.Run(program));

    [Theory]
    [InlineData("/F 5 definefont")]
    [InlineData("FontDirectory /F 5 put")]
    [InlineData("StandardEncoding 65 /B put")]
    [InlineData("findfont")]
    [InlineData("undefinefont")]
    [InlineData("findencoding")]
    [InlineData("/F /NoSuchMap [] composefont", Skip = PostScriptProgram.NotImplemented)]

    [InlineData("5 internaldict")]
    public void Error(string program) => Assert.Throws<PostScriptException>(() => PostScriptProgram.Run(program));
}
