using System;
using Xunit;

namespace PdfPixel.PostScript.Test;

public class TypeOperatorTests
{
    [Theory]
    [InlineData("5 type", "integertype", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("5.0 type", "realtype", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("true type", "booleantype", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("[1] type", "arraytype", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("{1} type", "arraytype", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("1 dict type", "dicttype", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("/a type", "nametype", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("(a) type", "stringtype", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("null type", "nulltype", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("mark type", "marktype", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("save type", "savetype", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("/add load type", "operatortype", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("0 packedarray type", "packedarraytype", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("currentfile type", "filetype", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("gstate type", "gstatetype", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("5 type xcheck", "true", Skip = PostScriptProgram.NotImplemented)]

    [InlineData("null", "null", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("[null] length", "1", Skip = PostScriptProgram.NotImplemented)]

    [InlineData("/add cvx cvlit", "/add", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("{1 2} cvlit", "[1 2]", Skip = PostScriptProgram.NotImplemented)]

    [InlineData("/abc cvx", "abc")]
    [InlineData("[1 2 /add cvx] cvx exec", "3")]
    [InlineData("/a [1 2] def /p a cvx def a 0 7 put p", "7 2")]
    [InlineData("5 cvx", "5")]

    [InlineData("{} xcheck", "true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("[] xcheck", "false", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("/a xcheck", "false", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("/a cvx xcheck", "true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("/add load xcheck", "true", Skip = PostScriptProgram.NotImplemented)]

    [InlineData("{1 2 add} executeonly exec", "3")]

    [InlineData("(abc) readonly 0 get", "97")]
    [InlineData("(abc) dup readonly pop dup 0 65 put", "(Abc)")]

    [InlineData("(a) rcheck", "true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("(a) noaccess rcheck", "false", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("{1} executeonly rcheck", "false", Skip = PostScriptProgram.NotImplemented)]

    [InlineData("(a) wcheck", "true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("(a) readonly wcheck", "false", Skip = PostScriptProgram.NotImplemented)]

    [InlineData("(3.3E1) cvi", "33")]
    [InlineData("-47.8 cvi", "-47")]
    [InlineData("520.9 cvi", "520")]

    [InlineData("5 cvr", "5.0")]
    [InlineData("(1.5) cvr", "1.5")]

    [InlineData("(abc) cvn", "/abc", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("(abc) cvx cvn", "abc", Skip = PostScriptProgram.NotImplemented)]

    [InlineData("/temp 12 string def 123 10 temp cvrs", "(123)", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("/temp 12 string def -123 10 temp cvrs", "(-123)", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("/temp 12 string def 123.4 10 temp cvrs", "(123.4)", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("/temp 12 string def 123 16 temp cvrs", "(7B)", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("/temp 12 string def -123 16 temp cvrs", "(FFFFFF85)", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("/temp 12 string def 123.4 16 temp cvrs", "(7B)", Skip = PostScriptProgram.NotImplemented)]

    [InlineData("/str 20 string def 123 456 add str cvs", "(579)", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("/str 20 string def mark str cvs", "(--nostringval--)", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("/str 20 string def true str cvs", "(true)", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("/str 20 string def /abc str cvs", "(abc)", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("/str 20 string def /add load str cvs", "(add)", Skip = PostScriptProgram.NotImplemented)]
    public void Result(string program, string operands) => Assert.Equal(operands, PostScriptProgram.Run(program));

    [Theory]
    [InlineData("{1} executeonly 0 get")]
    [InlineData("5 executeonly")]

    [InlineData("{1} noaccess exec")]
    [InlineData("(a) noaccess 0 get")]
    [InlineData("5 noaccess")]

    [InlineData("(abc) noaccess readonly 0 get")]
    [InlineData("5 readonly")]

    [InlineData("2147483648 cvi")]
    [InlineData("2147483647 1 add cvi")]
    [InlineData("(abc) cvi")]
    [InlineData("true cvi")]

    [InlineData("(abc) cvr")]
    [InlineData("true cvr")]

    [InlineData("5 cvn", Skip = PostScriptProgram.NotImplemented)]

    [InlineData("123 1 12 string cvrs", Skip = PostScriptProgram.NotImplemented)]

    [InlineData("123 2 string cvs", Skip = PostScriptProgram.NotImplemented)]
    public void Error(string program) => Assert.Throws<InvalidOperationException>(() => PostScriptProgram.Run(program));
}
