namespace PdfPixel.PostScript.Tokens;

/// <summary>
/// Built-in PostScript operators.
/// </summary>
public enum PostScriptOperator
{
    /// <summary>
    /// Not a built-in operator.
    /// </summary>
    Unknown,

    /// <summary>
    /// The <c>add</c> operator.
    /// </summary>
    Add,

    /// <summary>
    /// The <c>sub</c> operator.
    /// </summary>
    Sub,

    /// <summary>
    /// The <c>mul</c> operator.
    /// </summary>
    Mul,

    /// <summary>
    /// The <c>div</c> operator.
    /// </summary>
    Div,

    /// <summary>
    /// The <c>idiv</c> operator.
    /// </summary>
    Idiv,

    /// <summary>
    /// The <c>bitshift</c> operator.
    /// </summary>
    Bitshift,

    /// <summary>
    /// The <c>cvi</c> operator.
    /// </summary>
    Cvi,

    /// <summary>
    /// The <c>cvr</c> operator.
    /// </summary>
    Cvr,

    /// <summary>
    /// The <c>srand</c> operator.
    /// </summary>
    Srand,

    /// <summary>
    /// The <c>rand</c> operator.
    /// </summary>
    Rand,

    /// <summary>
    /// The <c>rrand</c> operator.
    /// </summary>
    Rrand,

    /// <summary>
    /// The <c>mod</c> operator.
    /// </summary>
    Mod,

    /// <summary>
    /// The <c>abs</c> operator.
    /// </summary>
    Abs,

    /// <summary>
    /// The <c>neg</c> operator.
    /// </summary>
    Neg,

    /// <summary>
    /// The <c>sqrt</c> operator.
    /// </summary>
    Sqrt,

    /// <summary>
    /// The <c>sin</c> operator.
    /// </summary>
    Sin,

    /// <summary>
    /// The <c>cos</c> operator.
    /// </summary>
    Cos,

    /// <summary>
    /// The <c>exp</c> operator.
    /// </summary>
    Exp,

    /// <summary>
    /// The <c>ln</c> operator.
    /// </summary>
    Ln,

    /// <summary>
    /// The <c>log</c> operator.
    /// </summary>
    Log,

    /// <summary>
    /// The <c>floor</c> operator.
    /// </summary>
    Floor,

    /// <summary>
    /// The <c>ceiling</c> operator.
    /// </summary>
    Ceiling,

    /// <summary>
    /// The <c>round</c> operator.
    /// </summary>
    Round,

    /// <summary>
    /// The <c>truncate</c> operator.
    /// </summary>
    Truncate,

    /// <summary>
    /// The <c>min</c> operator.
    /// </summary>
    Min,

    /// <summary>
    /// The <c>max</c> operator.
    /// </summary>
    Max,

    /// <summary>
    /// The <c>atan</c> operator.
    /// </summary>
    Atan,

    /// <summary>
    /// The <c>eq</c> operator.
    /// </summary>
    Eq,

    /// <summary>
    /// The <c>ne</c> operator.
    /// </summary>
    Ne,

    /// <summary>
    /// The <c>gt</c> operator.
    /// </summary>
    Gt,

    /// <summary>
    /// The <c>ge</c> operator.
    /// </summary>
    Ge,

    /// <summary>
    /// The <c>lt</c> operator.
    /// </summary>
    Lt,

    /// <summary>
    /// The <c>le</c> operator.
    /// </summary>
    Le,

    /// <summary>
    /// The <c>and</c> operator.
    /// </summary>
    And,

    /// <summary>
    /// The <c>or</c> operator.
    /// </summary>
    Or,

    /// <summary>
    /// The <c>xor</c> operator.
    /// </summary>
    Xor,

    /// <summary>
    /// The <c>not</c> operator.
    /// </summary>
    Not,

    /// <summary>
    /// The <c>dup</c> operator.
    /// </summary>
    Dup,

    /// <summary>
    /// The <c>exch</c> operator.
    /// </summary>
    Exch,

    /// <summary>
    /// The <c>pop</c> operator.
    /// </summary>
    Pop,

    /// <summary>
    /// The <c>roll</c> operator.
    /// </summary>
    Roll,

    /// <summary>
    /// The <c>index</c> operator.
    /// </summary>
    Index,

    /// <summary>
    /// The <c>copy</c> operator.
    /// </summary>
    Copy,

    /// <summary>
    /// The <c>clear</c> operator.
    /// </summary>
    Clear,

    /// <summary>
    /// The <c>mark</c> operator.
    /// </summary>
    Mark,

    /// <summary>
    /// The <c>count</c> operator.
    /// </summary>
    Count,

    /// <summary>
    /// The <c>counttomark</c> operator.
    /// </summary>
    CountToMark,

    /// <summary>
    /// The <c>cleartomark</c> operator.
    /// </summary>
    ClearToMark,

    /// <summary>
    /// The <c>stack</c> operator.
    /// </summary>
    Stack,

    /// <summary>
    /// The <c>pstack</c> operator.
    /// </summary>
    Pstack,

    /// <summary>
    /// The <c>=</c> operator.
    /// </summary>
    PrintText,

    /// <summary>
    /// The <c>==</c> operator.
    /// </summary>
    PrintSyntax,

    /// <summary>
    /// The <c>print</c> operator.
    /// </summary>
    Print,

    /// <summary>
    /// The <c>flush</c> operator.
    /// </summary>
    Flush,

    /// <summary>
    /// The <c>exec</c> operator.
    /// </summary>
    Exec,

    /// <summary>
    /// The <c>if</c> operator.
    /// </summary>
    If,

    /// <summary>
    /// The <c>ifelse</c> operator.
    /// </summary>
    IfElse,

    /// <summary>
    /// The <c>for</c> operator.
    /// </summary>
    For,

    /// <summary>
    /// The <c>forall</c> operator.
    /// </summary>
    ForAll,

    /// <summary>
    /// The <c>repeat</c> operator.
    /// </summary>
    Repeat,

    /// <summary>
    /// The <c>loop</c> operator.
    /// </summary>
    Loop,

    /// <summary>
    /// The <c>exit</c> operator.
    /// </summary>
    Exit,

    /// <summary>
    /// The <c>stop</c> operator.
    /// </summary>
    Stop,

    /// <summary>
    /// The <c>stopped</c> operator.
    /// </summary>
    Stopped,

    /// <summary>
    /// The <c>bind</c> operator.
    /// </summary>
    Bind,

    /// <summary>
    /// The <c>array</c> operator.
    /// </summary>
    Array,

    /// <summary>
    /// The <c>dict</c> operator.
    /// </summary>
    Dict,

    /// <summary>
    /// The <c>def</c> operator.
    /// </summary>
    Def,

    /// <summary>
    /// The <c>store</c> operator.
    /// </summary>
    Store,

    /// <summary>
    /// The <c>undef</c> operator.
    /// </summary>
    Undef,

    /// <summary>
    /// The <c>cleardictstack</c> operator.
    /// </summary>
    ClearDictStack,

    /// <summary>
    /// The <c>put</c> operator.
    /// </summary>
    Put,

    /// <summary>
    /// The <c>begin</c> operator.
    /// </summary>
    Begin,

    /// <summary>
    /// The <c>get</c> operator.
    /// </summary>
    Get,

    /// <summary>
    /// The <c>where</c> operator.
    /// </summary>
    Where,

    /// <summary>
    /// The <c>known</c> operator.
    /// </summary>
    Known,

    /// <summary>
    /// The <c>currentdict</c> operator.
    /// </summary>
    CurrentDict,

    /// <summary>
    /// The <c>end</c> operator.
    /// </summary>
    End,

    /// <summary>
    /// The <c>currentfile</c> operator.
    /// </summary>
    CurrentFile,

    /// <summary>
    /// The <c>closefile</c> operator.
    /// </summary>
    CloseFile,

    /// <summary>
    /// The <c>read</c> operator.
    /// </summary>
    Read,

    /// <summary>
    /// The <c>readstring</c> operator.
    /// </summary>
    ReadString,

    /// <summary>
    /// The <c>readhexstring</c> operator.
    /// </summary>
    ReadHexString,

    /// <summary>
    /// The <c>readline</c> operator.
    /// </summary>
    ReadLine,

    /// <summary>
    /// The <c>eexec</c> operator.
    /// </summary>
    Eexec,

    /// <summary>
    /// The <c>findresource</c> operator.
    /// </summary>
    FindResource,

    /// <summary>
    /// The <c>findfont</c> operator.
    /// </summary>
    FindFont,

    /// <summary>
    /// The <c>findencoding</c> operator.
    /// </summary>
    FindEncoding,

    /// <summary>
    /// The <c>definefont</c> operator.
    /// </summary>
    DefineFont,

    /// <summary>
    /// The <c>undefinefont</c> operator.
    /// </summary>
    UndefineFont,

    /// <summary>
    /// The <c>defineresource</c> operator.
    /// </summary>
    DefineResource,

    /// <summary>
    /// The <c>undefineresource</c> operator.
    /// </summary>
    UndefineResource,

    /// <summary>
    /// The <c>resourcestatus</c> operator.
    /// </summary>
    ResourceStatus,

    /// <summary>
    /// The <c>resourceforall</c> operator.
    /// </summary>
    ResourceForAll,

    /// <summary>
    /// The <c>.defineinstance</c> operator, the DefineResource procedure of the standard resource categories.
    /// It is not part of the language.
    /// </summary>
    DefineInstance,

    /// <summary>
    /// The <c>.undefineinstance</c> operator, the UndefineResource procedure of the standard resource categories.
    /// It is not part of the language.
    /// </summary>
    UndefineInstance,

    /// <summary>
    /// The <c>.findinstance</c> operator, the FindResource procedure of the standard resource categories.
    /// It is not part of the language.
    /// </summary>
    FindInstance,

    /// <summary>
    /// The <c>.instancestatus</c> operator, the ResourceStatus procedure of the standard resource categories.
    /// It is not part of the language.
    /// </summary>
    InstanceStatus,

    /// <summary>
    /// The <c>.instanceforall</c> operator, the ResourceForAll procedure of the standard resource categories.
    /// It is not part of the language.
    /// </summary>
    InstanceForAll,

    /// <summary>
    /// The <c>readonly</c> operator.
    /// </summary>
    ReadOnly,

    /// <summary>
    /// The <c>executeonly</c> operator.
    /// </summary>
    ExecuteOnly,

    /// <summary>
    /// The <c>noaccess</c> operator.
    /// </summary>
    NoAccess,

    /// <summary>
    /// The <c>load</c> operator.
    /// </summary>
    Load,

    /// <summary>
    /// The <c>save</c> operator.
    /// </summary>
    Save,

    /// <summary>
    /// The <c>restore</c> operator.
    /// </summary>
    Restore,

    /// <summary>
    /// The <c>setglobal</c> operator.
    /// </summary>
    SetGlobal,

    /// <summary>
    /// The <c>currentglobal</c> operator.
    /// </summary>
    CurrentGlobal,

    /// <summary>
    /// The <c>gcheck</c> operator.
    /// </summary>
    Gcheck,

    /// <summary>
    /// The <c>setshared</c> operator, an older name of <c>setglobal</c>.
    /// </summary>
    SetShared,

    /// <summary>
    /// The <c>currentshared</c> operator, an older name of <c>currentglobal</c>.
    /// </summary>
    CurrentShared,

    /// <summary>
    /// The <c>scheck</c> operator, an older name of <c>gcheck</c>.
    /// </summary>
    Scheck,

    /// <summary>
    /// The <c>vmstatus</c> operator.
    /// </summary>
    VmStatus,

    /// <summary>
    /// The <c>vmreclaim</c> operator.
    /// </summary>
    VmReclaim,

    /// <summary>
    /// The <c>setvmthreshold</c> operator.
    /// </summary>
    SetVmThreshold,

    /// <summary>
    /// The <c>defineuserobject</c> operator.
    /// </summary>
    DefineUserObject,

    /// <summary>
    /// The <c>undefineuserobject</c> operator.
    /// </summary>
    UndefineUserObject,

    /// <summary>
    /// The <c>execuserobject</c> operator.
    /// </summary>
    ExecUserObject,

    /// <summary>
    /// The <c>quit</c> operator.
    /// </summary>
    Quit,

    /// <summary>
    /// The <c>realtime</c> operator.
    /// </summary>
    RealTime,

    /// <summary>
    /// The <c>usertime</c> operator.
    /// </summary>
    UserTime,

    /// <summary>
    /// The <c>setuserparams</c> operator.
    /// </summary>
    SetUserParams,

    /// <summary>
    /// The <c>currentuserparams</c> operator.
    /// </summary>
    CurrentUserParams,

    /// <summary>
    /// The <c>gsave</c> operator.
    /// </summary>
    Gsave,

    /// <summary>
    /// The <c>grestore</c> operator.
    /// </summary>
    Grestore,

    /// <summary>
    /// The <c>grestoreall</c> operator.
    /// </summary>
    GrestoreAll,

    /// <summary>
    /// The <c>matrix</c> operator.
    /// </summary>
    Matrix,

    /// <summary>
    /// The <c>identmatrix</c> operator.
    /// </summary>
    IdentMatrix,

    /// <summary>
    /// The <c>defaultmatrix</c> operator.
    /// </summary>
    DefaultMatrix,

    /// <summary>
    /// The <c>currentmatrix</c> operator.
    /// </summary>
    CurrentMatrix,

    /// <summary>
    /// The <c>setmatrix</c> operator.
    /// </summary>
    SetMatrix,

    /// <summary>
    /// The <c>initmatrix</c> operator.
    /// </summary>
    InitMatrix,

    /// <summary>
    /// The <c>concat</c> operator.
    /// </summary>
    Concat,

    /// <summary>
    /// The <c>concatmatrix</c> operator.
    /// </summary>
    ConcatMatrix,

    /// <summary>
    /// The <c>invertmatrix</c> operator.
    /// </summary>
    InvertMatrix,

    /// <summary>
    /// The <c>translate</c> operator.
    /// </summary>
    Translate,

    /// <summary>
    /// The <c>scale</c> operator.
    /// </summary>
    Scale,

    /// <summary>
    /// The <c>rotate</c> operator.
    /// </summary>
    Rotate,

    /// <summary>
    /// The <c>transform</c> operator.
    /// </summary>
    Transform,

    /// <summary>
    /// The <c>dtransform</c> operator.
    /// </summary>
    Dtransform,

    /// <summary>
    /// The <c>itransform</c> operator.
    /// </summary>
    Itransform,

    /// <summary>
    /// The <c>idtransform</c> operator.
    /// </summary>
    Idtransform,

    /// <summary>
    /// The <c>[</c> operator.
    /// </summary>
    ArrayStart,

    /// <summary>
    /// The <c>]</c> operator.
    /// </summary>
    ArrayEnd,

    /// <summary>
    /// The <c>&lt;&lt;</c> operator.
    /// </summary>
    DictionaryStart,

    /// <summary>
    /// The <c>&gt;&gt;</c> operator.
    /// </summary>
    DictionaryEnd,

    /// <summary>
    /// The <c>length</c> operator.
    /// </summary>
    Length,

    /// <summary>
    /// The <c>maxlength</c> operator.
    /// </summary>
    MaxLength,

    /// <summary>
    /// The <c>string</c> operator.
    /// </summary>
    String,

    /// <summary>
    /// The <c>type</c> operator.
    /// </summary>
    Type,

    /// <summary>
    /// The <c>cvlit</c> operator.
    /// </summary>
    Cvlit,

    /// <summary>
    /// The <c>cvx</c> operator.
    /// </summary>
    Cvx,

    /// <summary>
    /// The <c>xcheck</c> operator.
    /// </summary>
    Xcheck,

    /// <summary>
    /// The <c>rcheck</c> operator.
    /// </summary>
    Rcheck,

    /// <summary>
    /// The <c>wcheck</c> operator.
    /// </summary>
    Wcheck,

    /// <summary>
    /// The <c>cvn</c> operator.
    /// </summary>
    Cvn,

    /// <summary>
    /// The <c>cvs</c> operator.
    /// </summary>
    Cvs,

    /// <summary>
    /// The <c>cvrs</c> operator.
    /// </summary>
    Cvrs,

    /// <summary>
    /// The <c>internaldict</c> operator.
    /// </summary>
    InternalDict,

    /// <summary>
    /// The <c>getinterval</c> operator.
    /// </summary>
    GetInterval,

    /// <summary>
    /// The <c>putinterval</c> operator.
    /// </summary>
    PutInterval,

    /// <summary>
    /// The <c>search</c> operator.
    /// </summary>
    Search,

    /// <summary>
    /// The <c>anchorsearch</c> operator.
    /// </summary>
    AnchorSearch,

    /// <summary>
    /// The <c>token</c> operator.
    /// </summary>
    Token,

    /// <summary>
    /// The <c>aload</c> operator.
    /// </summary>
    Aload,

    /// <summary>
    /// The <c>astore</c> operator.
    /// </summary>
    Astore,

    /// <summary>
    /// The <c>packedarray</c> operator.
    /// </summary>
    PackedArray,

    /// <summary>
    /// The <c>setpacking</c> operator.
    /// </summary>
    SetPacking,

    /// <summary>
    /// The <c>currentpacking</c> operator.
    /// </summary>
    CurrentPacking,

    /// <summary>
    /// The <c>countdictstack</c> operator.
    /// </summary>
    CountDictStack,

    /// <summary>
    /// The <c>dictstack</c> operator.
    /// </summary>
    DictStack,

    /// <summary>
    /// The <c>countexecstack</c> operator.
    /// </summary>
    CountExecStack,

    /// <summary>
    /// The <c>execstack</c> operator.
    /// </summary>
    ExecStack,

    /// <summary>
    /// The <c>handleerror</c> operator.
    /// </summary>
    HandleError,

    /// <summary>
    /// The <c>.error</c> operator, which the standard error handlers consist of. It is not part of the language.
    /// </summary>
    RecordError
}
