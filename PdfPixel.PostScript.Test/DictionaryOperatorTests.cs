using Xunit;

namespace PdfPixel.PostScript.Test;

public class DictionaryOperatorTests
{
    [Theory]
    [InlineData("5 dict length", "0")]
    [InlineData("5 dict type", "dicttype")]

    [InlineData("<< /a 1 /b (x) >> /b get", "(x)")]
    [InlineData("<< /a 1 2 add >> /a get", "3")]
    [InlineData("<< /a 1 >> length", "1")]

    [InlineData("/mydict 5 dict def mydict length mydict maxlength", "0 5")]
    [InlineData("/mydict 5 dict def mydict /firstkey (firstvalue) put mydict length", "1")]
    [InlineData("1 dict dup /a 1 put dup /b 2 put dup maxlength exch length ge", "true")]

    [InlineData("5 dict begin /a 1 def a end", "1")]
    [InlineData("5 dict begin /a 1 def end /a where", "false")]

    [InlineData("/ncnt 1 def /ncnt ncnt 1 add def ncnt", "2")]
    [InlineData("(a) 5 def a", "5")]

    [InlineData("/avg {add 2 div} def /avg load", "{add 2 div}")]

    [InlineData("/abc 123 store abc", "123")]
    [InlineData("/a 1 def 1 dict begin /a 2 store end a", "2")]
    [InlineData("/a 1 def 1 dict begin /b 2 def /a 3 store currentdict /a known end", "false")]
    [InlineData("1 dict begin /c 4 store end /c where", "false")]
    [InlineData("globaldict /a 1 put /a 2 store globaldict /a get userdict /a known", "2 false")]
    [InlineData("(a) 1 store a", "1")]

    [InlineData("/mykey (myvalue) def currentdict /mykey get", "(myvalue)")]
    [InlineData("<< 5 (five) >> 5 get", "(five)")]
    [InlineData("<< true (yes) >> true get", "(yes)")]
    [InlineData("<< 1 (one) >> 1.0 get", "(one)")]

    [InlineData("/d 5 dict def d /abc 123 put d {} forall", "/abc 123")]

    [InlineData("/d << /a 1 >> def d /a undef d length", "0")]
    [InlineData("1 dict /nosuchname undef", "")]
    [InlineData("<< /x 1 >> dup (x) undef length", "0")]
    [InlineData("<< 1 2 >> dup 1.0 undef length", "0")]
    [InlineData("/d << /a 1 >> def save d /a undef restore d /a known", "true")]
    [InlineData("/d << /a 1 /b 2 >> def d {pop d exch undef} forall d length", "0")]

    [InlineData("/mydict 5 dict def mydict /total 0 put mydict /total known", "true")]
    [InlineData("/mydict 5 dict def mydict /total 0 put mydict /badname known", "false")]
    [InlineData("systemdict /add known", "true")]

    [InlineData("/abc 123 def /abc where {/abc get} if", "123")]
    [InlineData("/nosuchname where", "false")]

    [InlineData("<< /a 1 >> 5 dict copy /a get", "1")]

    [InlineData("/d 1 dict def d /a 1 put 0 d {exch pop add} forall", "1")]

    [InlineData("/d 1 dict def d begin currentdict d eq end", "true")]
    [InlineData("currentdict userdict eq", "true")]

    [InlineData("errordict type", "dicttype")]
    [InlineData("$error type", "dicttype")]
    [InlineData("systemdict type", "dicttype")]
    [InlineData("systemdict wcheck", "false")]
    [InlineData("userdict type", "dicttype")]
    [InlineData("globaldict type", "dicttype")]
    [InlineData("statusdict type", "dicttype")]
    [InlineData("globaldict wcheck statusdict wcheck", "true true")]
    [InlineData("systemdict /userdict get userdict eq", "true")]
    [InlineData("systemdict /systemdict get systemdict eq", "true")]

    [InlineData("countdictstack 1 dict begin countdictstack end exch sub", "1")]
    [InlineData("countdictstack array dictstack length countdictstack eq", "true")]
    [InlineData("10 array dictstack length countdictstack eq", "true")]
    [InlineData("10 array dictstack 0 get systemdict eq", "true")]
    [InlineData("3 dict dup begin 10 array dictstack end dup length 1 sub get eq", "true")]
    [InlineData("10 array dictstack 1 get globaldict eq", "true")]
    [InlineData("countdictstack 1 dict begin cleardictstack countdictstack ge", "true")]
    [InlineData("1 dict begin 1 dict begin cleardictstack countdictstack currentdict userdict eq", "3 true")]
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

    [InlineData("/add 5 store")]
    [InlineData("null 5 store")]
    [InlineData("/a store")]

    [InlineData("systemdict /add undef")]
    [InlineData("1 dict readonly /a undef")]
    [InlineData("5 /a undef")]

    [InlineData("cleardictstack end")]
    public void Error(string program) => Assert.Throws<PostScriptException>(() => PostScriptProgram.Run(program));
}
