using Xunit;

namespace PdfPixel.PostScript.Test;

public class MemoryOperatorTests
{
    [Theory]
    [InlineData("save 5 exch restore", "5")]
    [InlineData("/a 1 def save /a 2 def restore a", "1")]
    [InlineData("/a [1] def save a 0 2 put restore a", "[1]")]
    [InlineData("/a (x) def save a 0 121 put restore a", "(y)")]
    [InlineData("/a 1 def save /a 2 def save /a 3 def restore a exch restore a", "2 1")]
    [InlineData("/a 1 def save /a 2 def save pop restore a", "1")]
    [InlineData("save /X << >> /Generic defineresource pop restore /X /Generic resourcestatus", "false")]
    [InlineData("save 1183615869 internaldict /X 1 put restore 1183615869 internaldict /X known", "false")]
    [InlineData("save dup restore type", "savetype")]
    [InlineData("/s save def {s restore s restore} stopped exch type", "true savetype")]

    [InlineData("save globaldict /a 1 put restore a", "1")]
    [InlineData("true setglobal /a [1 2] def false setglobal save a 0 9 put restore a", "[9 2]")]
    [InlineData("true setglobal /d 1 dict def false setglobal save d /a 1 put restore d length", "1")]
    [InlineData("save true setglobal [1] false setglobal exch restore", "[1]")]
    [InlineData("save true setglobal restore currentglobal", "false")]
    [InlineData("true setglobal save false setglobal restore currentglobal", "true")]

    [InlineData("currentglobal", "false")]
    [InlineData("true setglobal currentglobal false setglobal", "true")]
    [InlineData("true setglobal {true 1 add} stopped currentglobal", "true 1 true false")]
    [InlineData("true setglobal {stop} stopped currentglobal", "true true")]

    [InlineData("5 gcheck", "true")]
    [InlineData("/a gcheck null gcheck", "true true")]
    [InlineData("[1] gcheck", "false")]
    [InlineData("(a) gcheck {1} gcheck 1 dict gcheck << >> gcheck 1 string gcheck", "false false false false false")]
    [InlineData("save gcheck", "false")]
    [InlineData("true setglobal [1] false setglobal gcheck", "true")]
    [InlineData("true setglobal (a) gcheck {1} gcheck 1 dict gcheck << >> gcheck 1 string gcheck", "true true true true true")]
    [InlineData("true setglobal {1 {2} (x)} dup 1 get gcheck exch 2 get gcheck", "true true")]
    [InlineData("true setglobal 1 1 packedarray gcheck", "true")]
    [InlineData("true setglobal (abc) false setglobal 0 1 getinterval gcheck", "true")]
    [InlineData("true setglobal {1} false setglobal cvlit gcheck", "true")]
    [InlineData("true setglobal 10 string false setglobal 5 exch cvs gcheck", "true")]
    [InlineData("((a)) true setglobal token pop gcheck exch gcheck", "true false")]
    [InlineData("systemdict gcheck globaldict gcheck", "true true")]
    [InlineData("userdict gcheck statusdict gcheck errordict gcheck $error gcheck", "false false false false")]

    [InlineData("true setglobal 1 dict dup /a (x) put /a get", "(x)")]
    [InlineData("1 dict true setglobal dup /a (x) put /a get", "(x)")]
    [InlineData("globaldict (a) 5 put a", "5")]

    [InlineData("vmstatus type 3 1 roll type 3 1 roll type", "integertype integertype integertype")]
    [InlineData("save pop vmstatus pop pop save pop vmstatus pop pop exch sub", "1")]
    [InlineData("vmstatus pop pop save restore vmstatus pop pop sub", "0")]
    [InlineData("-2 vmreclaim -1 vmreclaim 0 vmreclaim 1 vmreclaim 2 vmreclaim", "")]
    [InlineData("-1 setvmthreshold", "")]
    [InlineData("0 setvmthreshold 2147483647 setvmthreshold", "")]

    [InlineData("3 (a) defineuserobject UserObjects 3 get", "(a)")]
    [InlineData("3 (a) defineuserobject 3 execuserobject", "(a)")]
    [InlineData("3 {1 2 add} defineuserobject 3 execuserobject", "3")]
    [InlineData("3 (a) defineuserobject 1 execuserobject", "null")]
    [InlineData("0 1 defineuserobject 300 2 defineuserobject 0 execuserobject 300 execuserobject", "1 2")]
    [InlineData("0 1 defineuserobject 0 2 defineuserobject 0 execuserobject", "2")]
    [InlineData("3 (a) defineuserobject 3 undefineuserobject UserObjects 3 get", "null")]
    [InlineData("userdict /UserObjects known", "false")]
    [InlineData("1 dict begin /UserObjects 5 def 0 7 defineuserobject UserObjects end UserObjects 0 get", "5 7")]
    [InlineData("true setglobal 0 1 defineuserobject UserObjects gcheck", "false")]
    [InlineData("0 (x) defineuserobject save 0 (y) defineuserobject restore 0 execuserobject", "(x)")]
    [InlineData("save 0 1 defineuserobject restore userdict /UserObjects known", "false")]

    [InlineData("currentshared", "false")]
    [InlineData("true setshared currentshared false setshared", "true")]
    [InlineData("5 scheck", "true")]
    [InlineData("shareddict type", "dicttype")]
    [InlineData("shareddict globaldict eq", "true")]
    public void Result(string program, string operands) => Assert.Equal(operands, PostScriptProgram.Run(program));

    [Theory]
    [InlineData("save [1] exch restore")]
    [InlineData("save dup restore restore")]
    [InlineData("save save exch restore")]
    [InlineData("save 1 dict begin restore")]
    [InlineData("5 restore")]

    [InlineData("5 setglobal")]
    [InlineData("setglobal")]
    [InlineData("gcheck")]

    [InlineData("3 vmreclaim")]
    [InlineData("-3 vmreclaim")]
    [InlineData("1.5 vmreclaim")]
    [InlineData("-2 setvmthreshold")]

    [InlineData("0 execuserobject")]
    [InlineData("0 undefineuserobject")]
    [InlineData("0 1 defineuserobject 500 execuserobject")]
    [InlineData("0 1 defineuserobject 500 undefineuserobject")]
    [InlineData("-1 5 defineuserobject")]
    [InlineData("true 5 defineuserobject")]
    [InlineData("userdict /UserObjects 5 put 0 1 defineuserobject")]

    [InlineData("5 startjob", Skip = PostScriptProgram.NotImplemented)]
    public void Error(string program) => Assert.Throws<PostScriptException>(() => PostScriptProgram.Run(program));

    [Theory]
    [InlineData("globaldict /a [1] put")]
    [InlineData("globaldict [1] 5 put")]
    [InlineData("globaldict begin /a (x) def")]
    [InlineData("globaldict /s save put")]
    [InlineData("true setglobal 1 array false setglobal 0 (x) put")]
    [InlineData("(x) true setglobal 1 array astore")]
    [InlineData("(x) true setglobal 1 packedarray")]
    [InlineData("(x) true setglobal [ exch ]")]
    [InlineData("(x) true setglobal << /a 3 -1 roll >>")]
    [InlineData("[(x)] true setglobal 1 array copy")]
    [InlineData("<< /a (x) >> true setglobal 1 dict copy")]
    [InlineData("true setglobal 1 array false setglobal 0 [(x)] putinterval")]
    [InlineData("true setglobal 5 array dictstack")]
    [InlineData("/l (x) def true setglobal ({//l}) cvx exec")]
    public void LocalInGlobal(string program)
    {
        PostScriptException error = Assert.Throws<PostScriptException>(() => PostScriptProgram.Run(program));
        Assert.Equal("invalidaccess", error.ErrorName);
    }
}
