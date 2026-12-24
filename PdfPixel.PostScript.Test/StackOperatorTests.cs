using System;
using Xunit;

namespace PdfPixel.PostScript.Test;

public class StackOperatorTests
{
    [Theory]
    [InlineData("1 2 3 pop", "1 2")]
    [InlineData("1 2 3 pop pop", "1")]

    [InlineData("1 2 exch", "2 1")]

    [InlineData("5 dup", "5 5")]
    [InlineData("[1] dup eq", "true")]

    [InlineData("(a) (b) (c) 2 copy", "(a) (b) (c) (b) (c)")]
    [InlineData("(a) (b) (c) 0 copy", "(a) (b) (c)")]

    [InlineData("(a) (b) (c) (d) 0 index", "(a) (b) (c) (d) (d)")]
    [InlineData("(a) (b) (c) (d) 3 index", "(a) (b) (c) (d) (a)")]

    [InlineData("(a) (b) (c) 3 -1 roll", "(b) (c) (a)")]
    [InlineData("(a) (b) (c) 3 1 roll", "(c) (a) (b)")]
    [InlineData("(a) (b) (c) 3 0 roll", "(a) (b) (c)")]

    [InlineData("1 2 3 clear", "")]

    [InlineData("clear count", "0")]
    [InlineData("clear 1 2 3 count", "1 2 3 3")]

    [InlineData("mark", "mark")]

    [InlineData("1 mark 2 3 counttomark", "1 mark 2 3 2")]
    [InlineData("1 mark counttomark", "1 mark 0")]

    [InlineData("1 mark 2 3 cleartomark", "1")]
    public void Result(string program, string operands) => Assert.Equal(operands, PostScriptProgram.Run(program));

    [Theory]
    [InlineData("pop")]

    [InlineData("1 exch")]

    [InlineData("dup")]

    [InlineData("1 -1 copy")]
    [InlineData("1 2 copy")]

    [InlineData("1 -1 index")]
    [InlineData("1 1 index")]

    [InlineData("1 2 -1 1 roll")]
    [InlineData("1 2 3 1 roll")]

    [InlineData("1 counttomark")]

    [InlineData("1 cleartomark")]
    public void Error(string program) => Assert.Throws<InvalidOperationException>(() => PostScriptProgram.Run(program));
}
