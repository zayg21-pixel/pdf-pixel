using Xunit;

namespace PdfPixel.PostScript.Test;

public class SystemOperatorTests
{
    [Theory]
    [InlineData("version type", "stringtype")]
    [InlineData("version cvi type", "integertype")]
    [InlineData("version wcheck version gcheck product wcheck product gcheck", "false true false true")]
    [InlineData("languagelevel type", "integertype")]
    [InlineData("languagelevel", "3")]
    [InlineData("systemdict /languagelevel get type", "integertype")]
    [InlineData("product type", "stringtype")]
    [InlineData("revision type", "integertype")]
    [InlineData("serialnumber type", "integertype")]
    [InlineData("realtime type", "integertype")]
    [InlineData("usertime type", "integertype")]
    [InlineData("usertime usertime exch sub 0 ge", "true")]

    [InlineData("true echo", "", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("systemdict /executive known", "true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("systemdict /prompt known", "true", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("serverdict /exitserver known", "true", Skip = PostScriptProgram.NotImplemented)]

    [InlineData("currentsystemparams type", "dicttype", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("currentuserparams type", "dicttype")]
    [InlineData("currentuserparams currentuserparams eq", "false")]
    [InlineData("currentuserparams /MaxFormItem 1234567 put currentuserparams /MaxFormItem get 1234567 eq", "false")]
    [InlineData("true setglobal currentuserparams gcheck", "true")]
    [InlineData("<< /MaxFormItem 1000 >> setuserparams currentuserparams /MaxFormItem get", "1000")]
    [InlineData("<< /MaxFormItem 1000 >> setuserparams save << /MaxFormItem 2000 >> setuserparams restore currentuserparams /MaxFormItem get", "1000")]
    [InlineData("<< /NoSuchParameter 5 >> setuserparams currentuserparams /NoSuchParameter known", "false")]
    [InlineData("<< 5 6 >> setuserparams", "")]
    [InlineData("<< /MaxFormItem 1000 >> setuserparams {<< /JobName 5 /MaxFormItem 77 >> setuserparams} stopped exch pop currentuserparams /MaxFormItem get", "true 1000")]
    [InlineData("<< /JobName (abc) >> setuserparams currentuserparams /JobName get", "(abc)")]
    [InlineData("<< /JobName (ab\\000c) >> setuserparams currentuserparams /JobName get", "(ab)")]
    [InlineData("<< /JobName 200 string dup 0 1 199 {97 put dup} for pop >> setuserparams currentuserparams /JobName get length", "100")]
    [InlineData("/s (abc) def << /JobName s >> setuserparams s 0 120 put currentuserparams /JobName get dup wcheck", "(abc) false")]
    [InlineData("<< /VMThreshold 2000000 >> setuserparams currentuserparams /VMThreshold get", "2000000")]
    [InlineData("3000000 setvmthreshold currentuserparams /VMThreshold get", "3000000")]
    [InlineData("save 3000000 setvmthreshold restore currentuserparams /VMThreshold get 3000000 eq", "false")]
    [InlineData("currentuserparams /VMThreshold get 3000000 setvmthreshold -1 setvmthreshold currentuserparams /VMThreshold get eq", "true")]
    [InlineData("-1 vmreclaim currentuserparams /VMReclaim get", "-1")]
    [InlineData("-1 vmreclaim 2 vmreclaim currentuserparams /VMReclaim get", "-1")]

    [InlineData("mark cachestatus counttomark /n exch def cleartomark n", "7", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("1000 setcachelimit", "", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("mark 100 200 300 setcacheparams", "", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("currentcacheparams counttomark /n exch def cleartomark n", "3", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("mark 1000 setucacheparams", "", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("ucachestatus counttomark /n exch def cleartomark n", "5", Skip = PostScriptProgram.NotImplemented)]
    public void Result(string program, string operands) => Assert.Equal(operands, PostScriptProgram.Run(program));

    [Theory]
    [InlineData("5 setuserparams")]
    [InlineData("setuserparams")]
    [InlineData("<< /VMThreshold true >> setuserparams")]
    [InlineData("<< /VMThreshold 5.5 >> setuserparams")]
    [InlineData("<< /VMThreshold -5 >> setuserparams")]
    [InlineData("<< /JobName 5 >> setuserparams")]
    [InlineData("<< /MaxFormItem (a) >> setuserparams")]
    [InlineData("1 dict noaccess setuserparams")]
    [InlineData("5 setsystemparams", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("(%nosuchdevice%) currentdevparams", Skip = PostScriptProgram.NotImplemented)]
    [InlineData("(%nosuchdevice%) << >> setdevparams", Skip = PostScriptProgram.NotImplemented)]
    public void Error(string program) => Assert.Throws<PostScriptException>(() => PostScriptProgram.Run(program));
}
