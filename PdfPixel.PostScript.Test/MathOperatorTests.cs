using System;
using Xunit;

namespace PdfPixel.PostScript.Test;

public class MathOperatorTests
{
    [Theory]
    [InlineData("3 4 add", "7")]
    [InlineData("9.9 1.1 add", "11.0")]
    [InlineData("3 1.0 add", "4.0")]
    [InlineData("2147483647 1 add", "2147483648.0")]
    [InlineData("2147483647 2 add", "2147483648.0")]
    [InlineData("16777217 0 add", "16777217")]

    [InlineData("3 4 sub", "-1")]
    [InlineData("1.5 3 sub", "-1.5")]
    [InlineData("16777217 16777216 sub", "1")]
    [InlineData("-2147483648 1 sub", "-2147483648.0")]

    [InlineData("3 4 mul", "12")]
    [InlineData("2 1.5 mul", "3.0")]
    [InlineData("46340 46340 mul", "2147395600")]
    [InlineData("65536 65536 mul", "4294967296.0")]

    [InlineData("3 2 div", "1.5")]
    [InlineData("4 2 div", "2.0")]

    [InlineData("3 2 idiv", "1")]
    [InlineData("4 2 idiv", "2")]
    [InlineData("-5 2 idiv", "-2")]

    [InlineData("5 3 mod", "2")]
    [InlineData("5 2 mod", "1")]
    [InlineData("-5 3 mod", "-2")]

    [InlineData("4.5 abs", "4.5")]
    [InlineData("-3 abs", "3")]
    [InlineData("0 abs", "0")]
    [InlineData("-2147483648 abs", "2147483648.0")]

    [InlineData("4.5 neg", "-4.5")]
    [InlineData("-3 neg", "3")]
    [InlineData("-2147483648 neg", "2147483648.0")]

    [InlineData("3.2 ceiling", "4.0")]
    [InlineData("-4.8 ceiling", "-4.0")]
    [InlineData("99 ceiling", "99")]

    [InlineData("3.2 floor", "3.0")]
    [InlineData("-4.8 floor", "-5.0")]
    [InlineData("99 floor", "99")]

    [InlineData("3.2 round", "3.0")]
    [InlineData("6.5 round", "7.0")]
    [InlineData("-4.8 round", "-5.0")]
    [InlineData("-6.5 round", "-6.0")]
    [InlineData("99 round", "99")]

    [InlineData("3.2 truncate", "3.0")]
    [InlineData("-4.8 truncate", "-4.0")]
    [InlineData("99 truncate", "99")]

    [InlineData("9 sqrt", "3.0")]

    [InlineData("0 1 atan", "0.0")]
    [InlineData("1 0 atan", "90.0")]
    [InlineData("-100 0 atan", "270.0")]
    [InlineData("4 4 atan", "45.0")]

    [InlineData("0 cos", "1.0")]
    [InlineData("90 cos round", "0.0")]

    [InlineData("0 sin", "0.0")]
    [InlineData("30 sin", "0.5")]
    [InlineData("90 sin", "1.0")]

    [InlineData("9 0.5 exp", "3.0")]
    [InlineData("-9 -1 exp", "-0.111111")]

    [InlineData("10 ln", "2.30259")]
    [InlineData("100 ln", "4.60517")]

    [InlineData("10 log", "1.0")]
    [InlineData("100 log", "2.0")]

    [InlineData("rand 0 ge", "true")]
    [InlineData("rand type", "integertype", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("5 srand rand 5 srand rand eq", "true")]
    [InlineData("rrand type", "integertype", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("rand pop rrand rand exch srand rand eq", "true")]
    public void Result(string program, string operands) => Assert.Equal(operands, PostScriptProgram.Run(program));

    [Theory]
    [InlineData("true 1 add")]
    [InlineData("(5) 1 add")]
    [InlineData("1 add")]

    [InlineData("1e30 1e30 mul")]

    [InlineData("1 0 div")]

    [InlineData("5 0 idiv")]
    [InlineData("5.0 2 idiv")]
    [InlineData("5 2.0 idiv")]
    [InlineData("-2147483648 -1 idiv")]

    [InlineData("5 0 mod")]
    [InlineData("7.5 2 mod")]

    [InlineData("-1 sqrt")]

    [InlineData("0 0 atan")]

    [InlineData("-8 0.5 exp")]

    [InlineData("0 ln")]

    [InlineData("0 log")]

    [InlineData("5.0 srand")]
    public void Error(string program) => Assert.Throws<InvalidOperationException>(() => PostScriptProgram.Run(program));
}
