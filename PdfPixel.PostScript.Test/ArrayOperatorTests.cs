using Xunit;

namespace PdfPixel.PostScript.Test;

public class ArrayOperatorTests
{
    [Theory]
    [InlineData("3 array", "[null null null]")]

    [InlineData("[5 4 3]", "[5 4 3]")]
    [InlineData("mark 5 4 3 counttomark array astore exch pop", "[5 4 3]", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("[1 2 add]", "[3]")]
    [InlineData("[", "mark")]

    [InlineData("[1 2 4] length", "3")]
    [InlineData("[ ] length", "0")]
    [InlineData("/ar 20 array def ar length", "20")]
    [InlineData("{1 2 add} length", "3")]

    [InlineData("[31 41 59] 0 get", "31")]
    [InlineData("[0 (string1) [ ] {add 2 div}] 2 get", "[]")]

    [InlineData("/ar [5 17 3 8] def ar 2 (abcd) put ar", "[5 17 (abcd) 8]")]

    [InlineData("[9 8 7 6 5] 1 3 getinterval", "[8 7 6]")]
    [InlineData("/a [1 2 3] def a 1 1 getinterval 0 9 put a", "[1 9 3]")]
    [InlineData("[1 2 3 4 5] 1 3 getinterval 1 2 getinterval", "[3 4]")]
    [InlineData("0 [1 2 4] 1 2 getinterval {add} forall", "6")]
    [InlineData("{1 2 add} 0 2 getinterval exec", "1 2")]
    [InlineData("[1 2 3] 1 2 getinterval cvx", "{2 3}")]
    [InlineData("{1 2 3} 1 2 getinterval cvlit", "[2 3]")]
    [InlineData("/a [1 2 3] def a 0 2 getinterval a 0 2 getinterval eq", "true")]
    [InlineData("/a [1 1 1] def a 0 2 getinterval a 1 2 getinterval eq", "false")]
    [InlineData("/a [1 2 3] def save a 1 2 getinterval 0 9 put restore a", "[1 2 3]")]

    [InlineData("/ar [5 8 2 7 3] def ar 1 [(a) (b) (c)] putinterval ar", "[5 (a) (b) (c) 3]")]
    [InlineData("/ar [1 2 3] def ar 0 {4 5} putinterval ar", "[4 5 3]")]

    [InlineData("(a) (bcd) (ef) 3 array astore", "[(a) (bcd) (ef)]", Skip = PostScriptProgram.NotImplemented)]

    [InlineData("[23 (ab) -6] aload", "23 (ab) -6 [23 (ab) -6]", Skip = PostScriptProgram.NotImplemented)]

    [InlineData("/a1 [1 2 3] def a1 dup length array copy", "[1 2 3]")]
    [InlineData("[1 2] [7 8 9] copy", "[1 2]")]
    [InlineData("/a [7 8 9] def [1 2] a copy pop a", "[1 2 9]")]

    [InlineData("0 [13 29 3 -8 21] {add} forall", "58")]
    [InlineData("[1 2 3] {dup 2 eq {exit} if} forall", "1 2")]

    [InlineData("1 2 3 3 packedarray aload pop", "1 2 3", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("1 2 3 3 packedarray type", "packedarraytype", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("1 2 2 packedarray length", "2", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("1 2 2 packedarray 1 get", "2", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("0 1 2 2 packedarray {add} forall", "3", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("currentpacking", "false", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("true setpacking currentpacking", "true", Skip = PostScriptProgram.NotImplemented)]
    public void Result(string program, string operands) => Assert.Equal(operands, PostScriptProgram.Run(program));

    [Theory]
    [InlineData("-1 array")]
    [InlineData("3.0 array")]
    [InlineData("2147483647 array")]

    [InlineData("1 2 ]")]

    [InlineData("[1] 1 get")]
    [InlineData("[1] -1 get")]

    [InlineData("[1] 1 5 put")]
    [InlineData("[1] readonly 0 5 put")]

    [InlineData("[1 2] 1 2 getinterval")]

    [InlineData("[1 2] 1 [3 4] putinterval")]
    [InlineData("[1 2] 0 (a) putinterval")]

    [InlineData("1 3 array astore", Skip = PostScriptProgram.NotImplemented)]

    [InlineData("[1 2] 1 array copy")]

    [InlineData("5 {} forall")]

    [InlineData("1 2 2 packedarray 0 5 put", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("5 setpacking", Skip = PostScriptProgram.NotImplemented)]
    public void Error(string program) => Assert.Throws<PostScriptException>(() => PostScriptProgram.Run(program));
}
