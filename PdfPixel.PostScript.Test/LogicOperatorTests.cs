using System;
using Xunit;

namespace PdfPixel.PostScript.Test;

public class LogicOperatorTests
{
    [Theory]
    [InlineData("4.0 4 eq", "true")]
    [InlineData("(abc) (abc) eq", "true")]
    [InlineData("(abc) /abc eq", "true")]
    [InlineData("[1 2 3] dup eq", "true")]
    [InlineData("[1 2 3] [1 2 3] eq", "false")]
    [InlineData("[1 2 3] dup cvx eq", "true")]
    [InlineData("true 1 eq", "false")]
    [InlineData("(5) 5 eq", "false")]
    [InlineData("16777217 16777216 eq", "false")]
    [InlineData("null null eq", "true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("mark mark eq", "true")]

    [InlineData("4.0 4 ne", "false")]
    [InlineData("(abc) (abd) ne", "true")]
    [InlineData("[1 2 3] [1 2 3] ne", "true")]

    [InlineData("4.2 4 ge", "true")]
    [InlineData("(abc) (d) ge", "false")]
    [InlineData("(aba) (ab) ge", "true")]
    [InlineData("(aba) (aba) ge", "true")]

    [InlineData("4.2 4 gt", "true")]
    [InlineData("4 4 gt", "false")]
    [InlineData("(abd) (abc) gt", "true")]

    [InlineData("4 4.2 le", "true")]
    [InlineData("4 4 le", "true")]
    [InlineData("(aba) (ab) le", "false")]

    [InlineData("4 4.2 lt", "true")]
    [InlineData("4 4 lt", "false")]
    [InlineData("(abc) (abd) lt", "true")]

    [InlineData("true true and", "true")]
    [InlineData("true false and", "false")]
    [InlineData("false true and", "false")]
    [InlineData("false false and", "false")]
    [InlineData("99 1 and", "1")]
    [InlineData("52 7 and", "4")]

    [InlineData("true not", "false")]
    [InlineData("false not", "true")]
    [InlineData("52 not", "-53")]

    [InlineData("true true or", "true")]
    [InlineData("true false or", "true")]
    [InlineData("false true or", "true")]
    [InlineData("false false or", "false")]
    [InlineData("17 5 or", "21")]

    [InlineData("true true xor", "false")]
    [InlineData("true false xor", "true")]
    [InlineData("false true xor", "true")]
    [InlineData("false false xor", "false")]
    [InlineData("7 3 xor", "4")]
    [InlineData("12 3 xor", "15")]

    [InlineData("true", "true")]
    [InlineData("systemdict /true known", "true")]
    [InlineData("false", "false")]
    [InlineData("systemdict /false known", "true")]

    [InlineData("7 3 bitshift", "56")]
    [InlineData("142 -3 bitshift", "17")]
    [InlineData("1 31 bitshift", "-2147483648")]
    [InlineData("1 32 bitshift", "0")]
    public void Result(string program, string operands) => Assert.Equal(operands, PostScriptProgram.Run(program));

    [Theory]
    [InlineData("(a) 1 ge")]
    [InlineData("/a /b ge")]

    [InlineData("true false gt")]

    [InlineData("true 1 and")]
    [InlineData("5.0 1 and")]

    [InlineData("5.5 not")]

    [InlineData("7.0 1 bitshift")]
    public void Error(string program) => Assert.Throws<InvalidOperationException>(() => PostScriptProgram.Run(program));
}
