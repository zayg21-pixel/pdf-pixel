using System;
using Xunit;

namespace PdfPixel.PostScript.Test;

public class DictionaryOperatorTests
{
    [Theory]
    [InlineData("5 dict length", "0", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("5 dict type", "dicttype", Skip = PostScriptProgram.NotImplemented)]

    [InlineData("<< /a 1 /b (x) >> /b get", "(x)")]
    [InlineData("<< /a 1 2 add >> /a get", "3")]
    [InlineData("<< /a 1 >> length", "1", Skip = PostScriptProgram.NotImplemented)]

    [InlineData("/mydict 5 dict def mydict length mydict maxlength", "0 5", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("/mydict 5 dict def mydict /firstkey (firstvalue) put mydict length", "1", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("1 dict dup /a 1 put dup /b 2 put dup maxlength exch length ge", "true", Skip = PostScriptProgram.NotImplemented)]

    [InlineData("5 dict begin /a 1 def a end", "1")]
    [InlineData("5 dict begin /a 1 def end /a where", "false")]

    [InlineData("/ncnt 1 def /ncnt ncnt 1 add def ncnt", "2")]
    [InlineData("(a) 5 def a", "5")]

    [InlineData("/avg {add 2 div} def /avg load", "{add 2 div}")]

    [InlineData("/abc 123 store abc", "123", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("/a 1 def 1 dict begin /a 2 store end a", "2", Skip = PostScriptProgram.NotImplemented)]

    [InlineData("/mykey (myvalue) def currentdict /mykey get", "(myvalue)")]
    [InlineData("<< 5 (five) >> 5 get", "(five)")]
    [InlineData("<< true (yes) >> true get", "(yes)")]
    [InlineData("<< 1 (one) >> 1.0 get", "(one)")]

    [InlineData("/d 5 dict def d /abc 123 put d {} forall", "/abc 123")]

    [InlineData("/d << /a 1 >> def d /a undef d length", "0", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("1 dict /nosuchname undef", "", Skip = PostScriptProgram.NotImplemented)]

    [InlineData("/mydict 5 dict def mydict /total 0 put mydict /total known", "true")]
    [InlineData("/mydict 5 dict def mydict /total 0 put mydict /badname known", "false")]
    [InlineData("systemdict /add known", "true")]

    [InlineData("/abc 123 def /abc where {/abc get} if", "123")]
    [InlineData("/nosuchname where", "false")]

    [InlineData("<< /a 1 >> 5 dict copy /a get", "1")]

    [InlineData("/d 1 dict def d /a 1 put 0 d {exch pop add} forall", "1")]

    [InlineData("/d 1 dict def d begin currentdict d eq end", "true")]
    [InlineData("currentdict userdict eq", "true")]

    [InlineData("errordict type", "dicttype", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("$error type", "dicttype", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("systemdict type", "dicttype", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("systemdict wcheck", "false", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("userdict type", "dicttype", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("globaldict type", "dicttype", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("statusdict type", "dicttype", Skip = PostScriptProgram.NotImplemented)]

    [InlineData("countdictstack 1 dict begin countdictstack end exch sub", "1", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("countdictstack array dictstack length countdictstack eq", "true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("countdictstack 1 dict begin cleardictstack countdictstack ge", "true", Skip = PostScriptProgram.NotImplemented)]
    public void Result(string program, string operands) => Assert.Equal(operands, PostScriptProgram.Run(program));

    [Theory]
    [InlineData("-1 dict")]
    [InlineData("5.0 dict")]

    [InlineData("<< /a >>")]
    [InlineData("<< mark 1 >>")]

    [InlineData("5 begin")]
    [InlineData("end")]

    [InlineData("/nosuchname load", Skip = PostScriptProgram.UnknownNamesAccepted)]

    [InlineData("1 dict /nosuchname get")]

    [InlineData("1 dict readonly /a 1 put")]
    public void Error(string program) => Assert.Throws<InvalidOperationException>(() => PostScriptProgram.Run(program));
}
