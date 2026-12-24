using Xunit;

namespace PdfPixel.PostScript.Test;

public class FontOperatorTests
{
    [Theory]
    [InlineData("/F << /FontType 3 /FontMatrix [1 0 0 1 0 0] /FontBBox [0 0 1 1] /Encoding StandardEncoding /BuildGlyph {pop pop 1 0 setcharwidth} /BuildChar {pop pop 1 0 setcharwidth} >> definefont type", "dicttype")]
    [InlineData("/F << /FontType 3 /FontMatrix [1 0 0 1 0 0] /FontBBox [0 0 1 1] /Encoding StandardEncoding /BuildGlyph {pop pop 1 0 setcharwidth} /BuildChar {pop pop 1 0 setcharwidth} >> definefont pop /F findfont /FontType get", "3", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("/F << /FontType 3 /FontMatrix [1 0 0 1 0 0] /FontBBox [0 0 1 1] /Encoding StandardEncoding /BuildGlyph {pop pop 1 0 setcharwidth} /BuildChar {pop pop 1 0 setcharwidth} >> definefont pop /F undefinefont /F /Font resourcestatus", "false", Skip = PostScriptProgram.NotImplemented)]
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

    [InlineData("StandardEncoding 65 get", "/A", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("StandardEncoding length", "256", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("ISOLatin1Encoding 233 get", "/eacute", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("ISOLatin1Encoding length", "256", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("/StandardEncoding findencoding 65 get", "/A", Skip = PostScriptProgram.NotImplemented)]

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
    [InlineData("/F /NoSuchMap [] composefont", Skip = PostScriptProgram.NotImplemented)]

    [InlineData("5 internaldict")]
    public void Error(string program) => Assert.Throws<PostScriptException>(() => PostScriptProgram.Run(program));
}
