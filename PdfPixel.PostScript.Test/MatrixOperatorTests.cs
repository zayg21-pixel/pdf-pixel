using System;
using Xunit;

namespace PdfPixel.PostScript.Test;

public class MatrixOperatorTests
{
    [Theory]
    [InlineData("matrix", "[1.0 0.0 0.0 1.0 0.0 0.0]", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("[2 0 0 2 5 5] identmatrix", "[1.0 0.0 0.0 1.0 0.0 0.0]", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("matrix defaultmatrix length", "6", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("initmatrix matrix currentmatrix matrix defaultmatrix aload pop 7 -1 roll aload pop 6 {7 -1 roll sub} repeat add add add add add", "0.0", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("[2 0 0 4 5 6] setmatrix matrix currentmatrix", "[2.0 0.0 0.0 4.0 5.0 6.0]", Skip = PostScriptProgram.NotImplemented)]

    [InlineData("10 20 matrix translate", "[1.0 0.0 0.0 1.0 10.0 20.0]", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("matrix setmatrix 10 20 translate matrix currentmatrix", "[1.0 0.0 0.0 1.0 10.0 20.0]", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("2 4 matrix scale", "[2.0 0.0 0.0 4.0 0.0 0.0]", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("matrix setmatrix 2 4 scale matrix currentmatrix", "[2.0 0.0 0.0 4.0 0.0 0.0]", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("90 matrix rotate", "[0.0 1.0 -1.0 0.0 0.0 0.0]", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("matrix setmatrix 90 rotate matrix currentmatrix", "[0.0 1.0 -1.0 0.0 0.0 0.0]", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("matrix setmatrix [2 0 0 4 5 6] concat matrix currentmatrix", "[2.0 0.0 0.0 4.0 5.0 6.0]", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("[2 0 0 2 0 0] [1 0 0 1 10 20] matrix concatmatrix", "[2.0 0.0 0.0 2.0 10.0 20.0]", Skip = PostScriptProgram.NotImplemented)]

    [InlineData("3 4 [2 0 0 4 5 6] transform", "11.0 22.0", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("[2 0 0 4 5 6] setmatrix 3 4 transform", "11.0 22.0", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("3 4 [2 0 0 4 5 6] dtransform", "6.0 16.0", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("[2 0 0 4 5 6] setmatrix 3 4 dtransform", "6.0 16.0", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("11 22 [2 0 0 4 5 6] itransform", "3.0 4.0", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("[2 0 0 4 5 6] setmatrix 11 22 itransform", "3.0 4.0", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("6 16 [2 0 0 4 5 6] idtransform", "3.0 4.0", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("[2 0 0 4 5 6] setmatrix 6 16 idtransform", "3.0 4.0", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("[2 0 0 4 0 0] matrix invertmatrix", "[0.5 0.0 0.0 0.25 0.0 0.0]", Skip = PostScriptProgram.NotImplemented)]
    public void Result(string program, string operands) => Assert.Equal(operands, PostScriptProgram.Run(program));

    [Theory]
    [InlineData("5 array identmatrix", Skip = PostScriptProgram.NotImplemented)]

    [InlineData("[0 0 0 0 0 0] matrix invertmatrix", Skip = PostScriptProgram.NotImplemented)]
    public void Error(string program) => Assert.Throws<InvalidOperationException>(() => PostScriptProgram.Run(program));
}
