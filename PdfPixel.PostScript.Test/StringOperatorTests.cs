using System;
using Xunit;

namespace PdfPixel.PostScript.Test;

public class StringOperatorTests
{
    [Theory]
    [InlineData("4 string length", "4", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("2 string 0 get", "0", Skip = PostScriptProgram.NotImplemented)]

    [InlineData("(abc\\n) length", "4", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("() length", "0", Skip = PostScriptProgram.NotImplemented)]

    [InlineData("(abc) 1 get", "98")]
    [InlineData("(a) 0 get", "97")]

    [InlineData("/st (abc) def st 0 65 put st", "(Abc)")]

    [InlineData("(abcde) 1 3 getinterval", "(bcd)", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("(abcde) 0 0 getinterval", "()", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("/s (abc) def s 1 1 getinterval 0 65 put s", "(aAc)", Skip = PostScriptProgram.NotImplemented)]

    [InlineData("/st (abc) def st 1 (de) putinterval st", "(ade)", Skip = PostScriptProgram.NotImplemented)]

    [InlineData("(abc) 5 string copy", "(abc)", Skip = PostScriptProgram.NotImplemented)]

    [InlineData("0 (abc) {add} forall", "294")]

    [InlineData("(abbc) (ab) anchorsearch", "(bc) (ab) true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("(abbc) (bb) anchorsearch", "(abbc) false", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("(abbc) (bc) anchorsearch", "(abbc) false", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("(abbc) (B) anchorsearch", "(abbc) false", Skip = PostScriptProgram.NotImplemented)]

    [InlineData("(abbc) (ab) search", "(bc) (ab) () true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("(abbc) (bb) search", "(c) (bb) (a) true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("(abbc) (bc) search", "() (bc) (ab) true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("(abbc) (B) search", "(abbc) false", Skip = PostScriptProgram.NotImplemented)]

    [InlineData("(15 (St1) {1 2 add}) token", "(\\(St1\\) {1 2 add}) 15 true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("(\\(St1\\){1 2 add}) token", "({1 2 add}) (St1) true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("({1 2 add}) token", "() {1 2 add} true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("( ) token", "false", Skip = PostScriptProgram.NotImplemented)]
    public void Result(string program, string operands) => Assert.Equal(operands, PostScriptProgram.Run(program));

    [Theory]
    [InlineData("-1 string", Skip = PostScriptProgram.NotImplemented)]

    [InlineData("(a) 1 get")]

    [InlineData("(abc) 0 256 put")]
    [InlineData("(abc) readonly 0 65 put")]

    [InlineData("(abc) 2 2 getinterval", Skip = PostScriptProgram.NotImplemented)]

    [InlineData("(abc) 2 (de) putinterval", Skip = PostScriptProgram.NotImplemented)]

    [InlineData("(abc) 2 string copy", Skip = PostScriptProgram.NotImplemented)]

    [InlineData("(\\(abc) token", Skip = PostScriptProgram.NotImplemented)]
    public void Error(string program) => Assert.Throws<InvalidOperationException>(() => PostScriptProgram.Run(program));
}
