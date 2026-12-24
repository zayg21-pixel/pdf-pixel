using Xunit;

namespace PdfPixel.PostScript.Test;

public class FileOperatorTests
{
    [Theory]
    [InlineData("(41424344>) /ASCIIHexDecode filter 2 string readstring", "(AB) true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("(4142>) /ASCIIHexDecode filter 3 string readstring", "(AB) false", Skip = PostScriptProgram.NotImplemented)]

    [InlineData("(%stdin) (r) file type", "filetype", Skip = PostScriptProgram.NotImplemented)]

    [InlineData("(abc) 0 () /SubFileDecode filter dup closefile status", "false", Skip = PostScriptProgram.NotImplemented)]

    [InlineData("(A) 0 () /SubFileDecode filter dup read 3 -1 roll read", "65 true false", Skip = PostScriptProgram.NotImplemented)]

    [InlineData("/s 4 string def s /NullEncode filter dup 65 write closefile s 0 get", "65", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("/s 4 string def s /NullEncode filter dup (AB) writestring closefile s 0 2 getinterval", "(AB)", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("/s 4 string def s /NullEncode filter dup (AB) writehexstring closefile s", "(4142)", Skip = PostScriptProgram.NotImplemented)]

    [InlineData("(41 42) 0 () /SubFileDecode filter 2 string readhexstring", "(AB) true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("(41 42) 0 () /SubFileDecode filter 3 string readhexstring", "(AB) false", Skip = PostScriptProgram.NotImplemented)]

    [InlineData("(ab\\ncd) 0 () /SubFileDecode filter 10 string readline", "(ab) true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("(ab) 0 () /SubFileDecode filter 10 string readline", "(ab) false", Skip = PostScriptProgram.NotImplemented)]

    [InlineData("(15 /a) 0 () /SubFileDecode filter token", "15 true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("( ) 0 () /SubFileDecode filter token", "false", Skip = PostScriptProgram.NotImplemented)]

    [InlineData("(abc) 0 () /SubFileDecode filter bytesavailable type", "integertype", Skip = PostScriptProgram.NotImplemented)]

    [InlineData("(abc) 0 () /SubFileDecode filter dup flushfile read", "false", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("(abc) 0 () /SubFileDecode filter resetfile", "", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("flush", "", Skip = PostScriptProgram.NotImplemented)]

    [InlineData("(abc) 0 () /SubFileDecode filter status", "true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("(no-such-file) status", "false", Skip = PostScriptProgram.NotImplemented)]

    [InlineData("currentfile type", "filetype")]
    [InlineData("currentfile currentfile eq", "true")]
    [InlineData("currentfile {currentfile} exec eq", "true")]
    [InlineData("currentfile (currentfile) cvx exec eq", "true")]

    [InlineData("currentfile 3 string readstring abc 7", "(abc) true 7")]
    [InlineData("currentfile 3 string readstring\r\nabc 7", "(abc) true 7")]
    [InlineData("currentfile 4 string readstring a\r\n) 7", "(a\r\n\\)) true 7")]
    [InlineData("currentfile 5 string readstring abc", "(abc) false")]
    [InlineData("/s 3 string def currentfile s readstring abc pop 0 65 put s", "(Abc)")]
    [InlineData("{currentfile dup closefile 3 string readstring} exec", "() false")]

    [InlineData("currentfile 2 string readhexstring 4x1\n4 2 7", "(AB) true 7")]
    [InlineData("currentfile 3 string readhexstring 41 4", "(A) false")]

    [InlineData("currentfile 9 string readline ab\n7", "(ab) true 7")]
    [InlineData("currentfile 9 string readline ab\r7", "(ab) true 7")]
    [InlineData("currentfile 9 string readline ab\r\n7", "(ab) true 7")]
    [InlineData("currentfile 9 string readline\r\nab\n7", "(ab) true 7")]
    [InlineData("currentfile 2 string readline ab\n7", "(ab) true 7")]
    [InlineData("currentfile 0 string readline \n7", "() true 7")]
    [InlineData("currentfile 9 string readline ab", "(ab) false")]
    [InlineData("{currentfile dup closefile 3 string readline} exec", "() false")]

    [InlineData("currentfile read A 7", "65 true 7")]
    [InlineData("currentfile read", "false")]
    [InlineData("{currentfile dup closefile read} exec", "false")]

    [InlineData("currentfile token abc 7", "abc true 7")]
    [InlineData("currentfile token {1 2} 7", "{1 2} true 7")]
    [InlineData("currentfile token   ", "false")]
    [InlineData("{currentfile dup closefile token} exec", "false")]

    [InlineData("1 dict begin /A 4 {string currentfile exch readstring pop} exec x}(y def A end", "(x}\\(y)")]
    [InlineData("/RD {string currentfile exch readstring pop} def 1 dict begin /A 4 RD x}(y def A end", "(x}\\(y)")]
    [InlineData("/X {string currentfile exch readstring pop} def 1 dict begin /A 4 X x}(y def A end", "(x}\\(y)")]
    [InlineData("/RD {string currentfile exch readstring pop} def /RD load 0 get", "string")]

    [InlineData("currentfile eexec \u00d9\u00d6oclT\u0097\u00d9A\u00ea}\u0094B\u00d7t\u00e3} \u00a9>\u00c8SJ\u00b2,\u00dc\u008d\u00db7", "3 7")]
    [InlineData("currentfile eexec\r\n\u00d9\u00d6ocl", "3")]
    [InlineData("currentfile eexec\nD9D66F636C5497D941EA7D9442D774E3\n7D20A93EC8534AB22CDC8DDB\n7", "3 7")]
    [InlineData("currentfile eexec D9D66F633CCA5402F196613145C642CD623BEF8A1A289A99FA95F24BFA", "true")]
    [InlineData("currentfile eexec D9D66F633A4C3C", "")]
    [InlineData("<D9D66F636C> eexec 7", "3 7")]
    [InlineData("(D9D66F636C) eexec 7", "3 7")]
    [InlineData("{<D9D66F633A5ACB2960> eexec 1} loop currentdict systemdict eq", "false")]
    [InlineData("() eexec", "")]

    [InlineData("(no-such-file*) {} 20 string filenameforall", "", Skip = PostScriptProgram.NotImplemented)]

    [InlineData("(abc) print", "", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("5 =", "", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("[1 2] ==", "", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("1 2 stack", "1 2")]
    [InlineData("1 2 pstack", "1 2")]

    [InlineData("currentobjectformat type", "integertype", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("1 setobjectformat currentobjectformat", "1", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("1 setobjectformat 5 1 printobject", "", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("1 setobjectformat /s 40 string def s /NullEncode filter dup 5 1 writeobject closefile s 0 get", "128", Skip = PostScriptProgram.NotImplemented)]
    public void Result(string program, string operands) => Assert.Equal(operands, PostScriptProgram.Run(program));

    [Theory]
    [InlineData("(abc) /NoSuchFilter filter", Skip = PostScriptProgram.NotImplemented)]

    [InlineData("(no-such-file) (r) file", Skip = PostScriptProgram.NotImplemented)]

    [InlineData("5 closefile")]

    [InlineData("currentfile 0 string readstring ")]
    [InlineData("currentfile 3 string readonly readstring abc")]
    [InlineData("currentfile executeonly 3 string readstring abc")]
    [InlineData("5 3 string readstring")]
    [InlineData("currentfile 3 readstring")]
    [InlineData("3 string readstring")]
    [InlineData("currentfile 1 string readline ab\n")]
    [InlineData("5 read")]
    [InlineData("currentfile token (abc")]

    [InlineData("(abc\\n) 0 () /SubFileDecode filter 2 string readline", Skip = PostScriptProgram.NotImplemented)]

    [InlineData("(no-such-file) run", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("5 eexec")]
    [InlineData("eexec")]
    [InlineData("<D9D66F636C> executeonly eexec")]
    [InlineData("<D9D66F637733D3E117643B> eexec")]

    [InlineData("(no-such-file) deletefile", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("(no-such-file) (other-file) renamefile", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("5 fileposition", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("5 0 setfileposition", Skip = PostScriptProgram.NotImplemented)]

    [InlineData("5 print", Skip = PostScriptProgram.NotImplemented)]

    [InlineData("5 setobjectformat", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("0 setobjectformat 5 1 printobject", Skip = PostScriptProgram.NotImplemented)]
    public void Error(string program) => Assert.Throws<PostScriptException>(() => PostScriptProgram.Run(program));
}
