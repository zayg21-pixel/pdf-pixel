using System;
using Xunit;

namespace PdfPixel.PostScript.Test;

public class TypeOperatorTests
{
    [Theory]
    [InlineData("5 type", "integertype")]
    [InlineData("5.0 type", "realtype")]
    [InlineData("true type", "booleantype")]
    [InlineData("/true load type", "booleantype")]
    [InlineData("[1] type", "arraytype")]
    [InlineData("{1} type", "arraytype")]
    [InlineData("1 dict type", "dicttype")]
    [InlineData("/a type", "nametype")]
    [InlineData("(a) type", "stringtype")]
    [InlineData("null type", "nulltype")]
    [InlineData("mark type", "marktype")]
    [InlineData("save type", "savetype")]
    [InlineData("/add load type", "operatortype")]
    [InlineData("0 packedarray type", "packedarraytype", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("currentfile type", "filetype")]
    [InlineData("gstate type", "gstatetype", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("5 type xcheck", "true")]

    [InlineData("null", "null")]
    [InlineData("[null] length", "1")]

    [InlineData("/add cvx cvlit", "/add")]
    [InlineData("{1 2} cvlit", "[1 2]")]
    [InlineData("/add load cvlit exec", "--add--")]

    [InlineData("/abc cvx", "abc")]
    [InlineData("[1 2 /add cvx] cvx exec", "3")]
    [InlineData("/a [1 2] def /p a cvx def a 0 7 put p", "7 2")]
    [InlineData("5 cvx", "5")]

    [InlineData("{} xcheck", "true")]
    [InlineData("[] xcheck", "false")]
    [InlineData("/a xcheck", "false")]
    [InlineData("/a cvx xcheck", "true")]
    [InlineData("/add load xcheck", "true")]
    [InlineData("(a) dup cvx xcheck exch xcheck", "true false")]

    [InlineData("{1 2 add} executeonly exec", "3")]

    [InlineData("(abc) readonly 0 get", "97")]
    [InlineData("(abc) dup readonly pop dup 0 65 put", "(Abc)")]

    [InlineData("(a) rcheck", "true")]
    [InlineData("(a) readonly rcheck", "true")]
    [InlineData("(a) noaccess rcheck", "false")]
    [InlineData("{1} executeonly rcheck", "false")]

    [InlineData("(a) wcheck", "true")]
    [InlineData("(a) readonly wcheck", "false")]
    [InlineData("1 dict dup readonly pop wcheck", "false")]

    [InlineData("(3.3E1) cvi", "33")]
    [InlineData("-47.8 cvi", "-47")]
    [InlineData("520.9 cvi", "520")]

    [InlineData("5 cvr", "5.0")]
    [InlineData("(1.5) cvr", "1.5")]

    [InlineData("(abc) cvn", "/abc")]
    [InlineData("(abc) cvx cvn", "abc")]

    [InlineData("/temp 12 string def 123 10 temp cvrs", "(123)")]
    [InlineData("/temp 12 string def -123 10 temp cvrs", "(-123)")]
    [InlineData("/temp 12 string def 123.4 10 temp cvrs", "(123.4)")]
    [InlineData("/temp 12 string def 123 16 temp cvrs", "(7B)")]
    [InlineData("/temp 12 string def -123 16 temp cvrs", "(FFFFFF85)")]
    [InlineData("/temp 12 string def 123.4 16 temp cvrs", "(7B)")]
    [InlineData("0 2 12 string cvrs", "(0)")]
    [InlineData("35 36 12 string cvrs", "(Z)")]

    [InlineData("/str 20 string def 123 456 add str cvs", "(579)")]
    [InlineData("/str 20 string def mark str cvs", "(--nostringval--)")]
    [InlineData("/str 20 string def true str cvs", "(true)")]
    [InlineData("/str 20 string def /abc str cvs", "(abc)")]
    [InlineData("/str 20 string def /add load str cvs", "(add)")]
    [InlineData("(abc) 20 string cvs", "(abc)")]
    [InlineData("5.0 20 string cvs cvr", "5.0")]
    [InlineData("/str (abcde) def 12 str cvs pop str", "(12cde)")]
    public void Result(string program, string operands) => Assert.Equal(operands, PostScriptProgram.Run(program));

    [Theory]
    [InlineData("type")]

    [InlineData("{1} executeonly 0 get")]
    [InlineData("5 executeonly")]

    [InlineData("{1} noaccess exec")]
    [InlineData("(a) noaccess 0 get")]
    [InlineData("5 noaccess")]

    [InlineData("(abc) noaccess readonly 0 get")]
    [InlineData("5 readonly")]

    [InlineData("5 rcheck")]
    [InlineData("5 wcheck")]

    [InlineData("2147483648 cvi")]
    [InlineData("2147483647 1 add cvi")]
    [InlineData("(abc) cvi")]
    [InlineData("true cvi")]

    [InlineData("(abc) cvr")]
    [InlineData("true cvr")]

    [InlineData("5 cvn")]
    [InlineData("(abc) noaccess cvn")]

    [InlineData("123 1 12 string cvrs")]
    [InlineData("123 37 12 string cvrs")]
    [InlineData("true 16 12 string cvrs")]
    [InlineData("3000000000.0 16 12 string cvrs")]

    [InlineData("123 2 string cvs")]
    [InlineData("123 5 string readonly cvs")]
    public void Error(string program) => Assert.Throws<InvalidOperationException>(() => PostScriptProgram.Run(program));
}
