using System;
using System.Collections.Generic;
using System.Linq;

namespace PdfPixel.PostScript.Tokens;

/// <summary>
/// Executable PostScript name with the built-in operator it names.
/// </summary>
public readonly struct PostScriptName : IEquatable<PostScriptName>
{
    private static readonly Dictionary<string, PostScriptOperator> _operators = new(StringComparer.Ordinal)
    {
        ["add"] = PostScriptOperator.Add,
        ["sub"] = PostScriptOperator.Sub,
        ["mul"] = PostScriptOperator.Mul,
        ["div"] = PostScriptOperator.Div,
        ["idiv"] = PostScriptOperator.Idiv,
        ["bitshift"] = PostScriptOperator.Bitshift,
        ["cvi"] = PostScriptOperator.Cvi,
        ["cvr"] = PostScriptOperator.Cvr,
        ["srand"] = PostScriptOperator.Srand,
        ["rand"] = PostScriptOperator.Rand,
        ["rrand"] = PostScriptOperator.Rrand,
        ["mod"] = PostScriptOperator.Mod,
        ["abs"] = PostScriptOperator.Abs,
        ["neg"] = PostScriptOperator.Neg,
        ["sqrt"] = PostScriptOperator.Sqrt,
        ["sin"] = PostScriptOperator.Sin,
        ["cos"] = PostScriptOperator.Cos,
        ["exp"] = PostScriptOperator.Exp,
        ["ln"] = PostScriptOperator.Ln,
        ["log"] = PostScriptOperator.Log,
        ["floor"] = PostScriptOperator.Floor,
        ["ceiling"] = PostScriptOperator.Ceiling,
        ["round"] = PostScriptOperator.Round,
        ["truncate"] = PostScriptOperator.Truncate,
        ["min"] = PostScriptOperator.Min,
        ["max"] = PostScriptOperator.Max,
        ["atan"] = PostScriptOperator.Atan,
        ["eq"] = PostScriptOperator.Eq,
        ["ne"] = PostScriptOperator.Ne,
        ["gt"] = PostScriptOperator.Gt,
        ["ge"] = PostScriptOperator.Ge,
        ["lt"] = PostScriptOperator.Lt,
        ["le"] = PostScriptOperator.Le,
        ["and"] = PostScriptOperator.And,
        ["or"] = PostScriptOperator.Or,
        ["xor"] = PostScriptOperator.Xor,
        ["not"] = PostScriptOperator.Not,
        ["dup"] = PostScriptOperator.Dup,
        ["exch"] = PostScriptOperator.Exch,
        ["pop"] = PostScriptOperator.Pop,
        ["roll"] = PostScriptOperator.Roll,
        ["index"] = PostScriptOperator.Index,
        ["copy"] = PostScriptOperator.Copy,
        ["clear"] = PostScriptOperator.Clear,
        ["mark"] = PostScriptOperator.Mark,
        ["count"] = PostScriptOperator.Count,
        ["counttomark"] = PostScriptOperator.CountToMark,
        ["cleartomark"] = PostScriptOperator.ClearToMark,
        ["stack"] = PostScriptOperator.Stack,
        ["pstack"] = PostScriptOperator.Pstack,
        ["="] = PostScriptOperator.PrintText,
        ["=="] = PostScriptOperator.PrintSyntax,
        ["print"] = PostScriptOperator.Print,
        ["flush"] = PostScriptOperator.Flush,
        ["exec"] = PostScriptOperator.Exec,
        ["if"] = PostScriptOperator.If,
        ["ifelse"] = PostScriptOperator.IfElse,
        ["for"] = PostScriptOperator.For,
        ["forall"] = PostScriptOperator.ForAll,
        ["repeat"] = PostScriptOperator.Repeat,
        ["loop"] = PostScriptOperator.Loop,
        ["exit"] = PostScriptOperator.Exit,
        ["stop"] = PostScriptOperator.Stop,
        ["stopped"] = PostScriptOperator.Stopped,
        ["bind"] = PostScriptOperator.Bind,
        ["array"] = PostScriptOperator.Array,
        ["dict"] = PostScriptOperator.Dict,
        ["def"] = PostScriptOperator.Def,
        ["store"] = PostScriptOperator.Store,
        ["undef"] = PostScriptOperator.Undef,
        ["cleardictstack"] = PostScriptOperator.ClearDictStack,
        ["put"] = PostScriptOperator.Put,
        ["begin"] = PostScriptOperator.Begin,
        ["get"] = PostScriptOperator.Get,
        ["where"] = PostScriptOperator.Where,
        ["known"] = PostScriptOperator.Known,
        ["currentdict"] = PostScriptOperator.CurrentDict,
        ["end"] = PostScriptOperator.End,
        ["currentfile"] = PostScriptOperator.CurrentFile,
        ["closefile"] = PostScriptOperator.CloseFile,
        ["read"] = PostScriptOperator.Read,
        ["readstring"] = PostScriptOperator.ReadString,
        ["readhexstring"] = PostScriptOperator.ReadHexString,
        ["readline"] = PostScriptOperator.ReadLine,
        ["eexec"] = PostScriptOperator.Eexec,
        ["findresource"] = PostScriptOperator.FindResource,
        ["findfont"] = PostScriptOperator.FindFont,
        ["findencoding"] = PostScriptOperator.FindEncoding,
        ["definefont"] = PostScriptOperator.DefineFont,
        ["undefinefont"] = PostScriptOperator.UndefineFont,
        ["defineresource"] = PostScriptOperator.DefineResource,
        ["undefineresource"] = PostScriptOperator.UndefineResource,
        ["resourcestatus"] = PostScriptOperator.ResourceStatus,
        ["resourceforall"] = PostScriptOperator.ResourceForAll,
        [".defineinstance"] = PostScriptOperator.DefineInstance,
        [".undefineinstance"] = PostScriptOperator.UndefineInstance,
        [".findinstance"] = PostScriptOperator.FindInstance,
        [".instancestatus"] = PostScriptOperator.InstanceStatus,
        [".instanceforall"] = PostScriptOperator.InstanceForAll,
        ["readonly"] = PostScriptOperator.ReadOnly,
        ["executeonly"] = PostScriptOperator.ExecuteOnly,
        ["noaccess"] = PostScriptOperator.NoAccess,
        ["load"] = PostScriptOperator.Load,
        ["save"] = PostScriptOperator.Save,
        ["restore"] = PostScriptOperator.Restore,
        ["setglobal"] = PostScriptOperator.SetGlobal,
        ["currentglobal"] = PostScriptOperator.CurrentGlobal,
        ["gcheck"] = PostScriptOperator.Gcheck,
        ["setshared"] = PostScriptOperator.SetShared,
        ["currentshared"] = PostScriptOperator.CurrentShared,
        ["scheck"] = PostScriptOperator.Scheck,
        ["vmstatus"] = PostScriptOperator.VmStatus,
        ["vmreclaim"] = PostScriptOperator.VmReclaim,
        ["setvmthreshold"] = PostScriptOperator.SetVmThreshold,
        ["defineuserobject"] = PostScriptOperator.DefineUserObject,
        ["undefineuserobject"] = PostScriptOperator.UndefineUserObject,
        ["execuserobject"] = PostScriptOperator.ExecUserObject,
        ["quit"] = PostScriptOperator.Quit,
        ["realtime"] = PostScriptOperator.RealTime,
        ["usertime"] = PostScriptOperator.UserTime,
        ["setuserparams"] = PostScriptOperator.SetUserParams,
        ["currentuserparams"] = PostScriptOperator.CurrentUserParams,
        ["gsave"] = PostScriptOperator.Gsave,
        ["grestore"] = PostScriptOperator.Grestore,
        ["grestoreall"] = PostScriptOperator.GrestoreAll,
        ["matrix"] = PostScriptOperator.Matrix,
        ["identmatrix"] = PostScriptOperator.IdentMatrix,
        ["defaultmatrix"] = PostScriptOperator.DefaultMatrix,
        ["currentmatrix"] = PostScriptOperator.CurrentMatrix,
        ["setmatrix"] = PostScriptOperator.SetMatrix,
        ["initmatrix"] = PostScriptOperator.InitMatrix,
        ["concat"] = PostScriptOperator.Concat,
        ["concatmatrix"] = PostScriptOperator.ConcatMatrix,
        ["invertmatrix"] = PostScriptOperator.InvertMatrix,
        ["translate"] = PostScriptOperator.Translate,
        ["scale"] = PostScriptOperator.Scale,
        ["rotate"] = PostScriptOperator.Rotate,
        ["transform"] = PostScriptOperator.Transform,
        ["dtransform"] = PostScriptOperator.Dtransform,
        ["itransform"] = PostScriptOperator.Itransform,
        ["idtransform"] = PostScriptOperator.Idtransform,
        ["["] = PostScriptOperator.ArrayStart,
        ["]"] = PostScriptOperator.ArrayEnd,
        ["<<"] = PostScriptOperator.DictionaryStart,
        [">>"] = PostScriptOperator.DictionaryEnd,
        ["length"] = PostScriptOperator.Length,
        ["maxlength"] = PostScriptOperator.MaxLength,
        ["string"] = PostScriptOperator.String,
        ["type"] = PostScriptOperator.Type,
        ["cvlit"] = PostScriptOperator.Cvlit,
        ["cvx"] = PostScriptOperator.Cvx,
        ["xcheck"] = PostScriptOperator.Xcheck,
        ["rcheck"] = PostScriptOperator.Rcheck,
        ["wcheck"] = PostScriptOperator.Wcheck,
        ["cvn"] = PostScriptOperator.Cvn,
        ["cvs"] = PostScriptOperator.Cvs,
        ["cvrs"] = PostScriptOperator.Cvrs,
        ["internaldict"] = PostScriptOperator.InternalDict,
        ["getinterval"] = PostScriptOperator.GetInterval,
        ["putinterval"] = PostScriptOperator.PutInterval,
        ["search"] = PostScriptOperator.Search,
        ["anchorsearch"] = PostScriptOperator.AnchorSearch,
        ["token"] = PostScriptOperator.Token,
        ["aload"] = PostScriptOperator.Aload,
        ["astore"] = PostScriptOperator.Astore,
        ["packedarray"] = PostScriptOperator.PackedArray,
        ["setpacking"] = PostScriptOperator.SetPacking,
        ["currentpacking"] = PostScriptOperator.CurrentPacking,
        ["countdictstack"] = PostScriptOperator.CountDictStack,
        ["dictstack"] = PostScriptOperator.DictStack,
        ["countexecstack"] = PostScriptOperator.CountExecStack,
        ["execstack"] = PostScriptOperator.ExecStack,
        ["handleerror"] = PostScriptOperator.HandleError,
        [".error"] = PostScriptOperator.RecordError
    };

    private static readonly Dictionary<PostScriptOperator, string> _texts = _operators.ToDictionary(entry => entry.Value, entry => entry.Key);

    /// <summary>
    /// Initializes the name from its text.
    /// </summary>
    /// <param name="text">The bare name as it appears in the PostScript source.</param>
    public PostScriptName(string text)
    {
        Text = text;
        Operator = (_operators.TryGetValue(text, out PostScriptOperator operation)) ? operation : PostScriptOperator.Unknown;
    }

    /// <summary>
    /// Initializes the name of a built-in operator.
    /// </summary>
    /// <param name="operation">The operator, not <see cref="PostScriptOperator.Unknown"/>.</param>
    public PostScriptName(PostScriptOperator operation)
    {
        if (!_texts.TryGetValue(operation, out string? text))
        {
            throw new ArgumentOutOfRangeException(nameof(operation), operation, "The operator has no name.");
        }

        Text = text;
        Operator = operation;
    }

    /// <summary>
    /// Gets the built-in operators.
    /// </summary>
    public static IReadOnlyCollection<PostScriptOperator> Operators => _operators.Values;

    /// <summary>
    /// Gets the bare name as it appears in the PostScript source.
    /// </summary>
    public string Text { get; }

    /// <summary>
    /// Gets the built-in operator of this name, <see cref="PostScriptOperator.Unknown"/> when there is none.
    /// </summary>
    public PostScriptOperator Operator { get; }

    /// <inheritdoc />
    public bool Equals(PostScriptName other)
    {
        if (Operator != other.Operator)
        {
            return false;
        }

        return Operator != PostScriptOperator.Unknown
            || string.Equals(Text, other.Text, StringComparison.Ordinal);
    }

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is PostScriptName other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode()
    {
        if (Operator != PostScriptOperator.Unknown)
        {
            return (int)Operator;
        }

        return (Text == null) ? 0 : StringComparer.Ordinal.GetHashCode(Text);
    }

    /// <summary>
    /// Returns true when both names are equal.
    /// </summary>
    public static bool operator ==(in PostScriptName left, in PostScriptName right) => left.Equals(right);

    /// <summary>
    /// Returns true when the names are not equal.
    /// </summary>
    public static bool operator !=(in PostScriptName left, in PostScriptName right) => !left.Equals(right);

    /// <inheritdoc />
    public override string ToString() => Text;
}
