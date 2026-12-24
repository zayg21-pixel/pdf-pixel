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
    [InlineData("1 dict begin /A 4 RD x}(y def A length", "4")]
    [InlineData("1 dict begin /A 4 -| x}(y def A length", "4")]
    [InlineData("1 dict begin /A 4 RD x}(y /B pop A length", "4")]
    [InlineData("1 dict begin /A 4 RD x}(y\u0001\u0002 def A length", "4")]
    [InlineData("2 array dup 0 4 RD x}(y dup 1 3 RD abc put {length} forall", "4 3")]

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

    [InlineData("(abc\\n) 0 () /SubFileDecode filter 2 string readline", Skip = PostScriptProgram.NotImplemented)]

    [InlineData("(no-such-file) run", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("5 eexec")]

    [InlineData("(no-such-file) deletefile", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("(no-such-file) (other-file) renamefile", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("5 fileposition", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("5 0 setfileposition", Skip = PostScriptProgram.NotImplemented)]

    [InlineData("5 print", Skip = PostScriptProgram.NotImplemented)]

    [InlineData("5 setobjectformat", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("0 setobjectformat 5 1 printobject", Skip = PostScriptProgram.NotImplemented)]
    public void Error(string program) => Assert.Throws<PostScriptException>(() => PostScriptProgram.Run(program));
}
