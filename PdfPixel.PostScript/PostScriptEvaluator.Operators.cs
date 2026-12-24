using Microsoft.Extensions.Logging;
using PdfPixel.Geometry;
using PdfPixel.PostScript.Graphics;
using PdfPixel.PostScript.Names;
using PdfPixel.PostScript.Stacks;
using PdfPixel.PostScript.Tokens;
using System;

namespace PdfPixel.PostScript;

public partial class PostScriptEvaluator
{
    private void ExecuteOperator(PostScriptOperator operation, PostScriptExecutionState state)
    {
        PostScriptOperandStack stack = state.Stack;

        switch (operation)
        {
            // Operand stack
            case PostScriptOperator.Dup:
            {
                stack.Duplicate();
                break;
            }
            case PostScriptOperator.Exch:
            {
                stack.Exchange();
                break;
            }
            case PostScriptOperator.Pop:
            {
                stack.Pop();
                break;
            }
            case PostScriptOperator.Roll:
            {
                stack.Ensure(2);
                int shift = stack.PopInteger();
                int count = stack.PopInteger();
                stack.Roll(count, shift);
                break;
            }
            case PostScriptOperator.Index:
            {
                stack.Index(stack.PopInteger());
                break;
            }
            case PostScriptOperator.Copy:
            {
                CopyOperator(stack);
                break;
            }
            case PostScriptOperator.Clear:
            {
                stack.Clear();
                break;
            }
            case PostScriptOperator.Mark:
            case PostScriptOperator.ArrayStart:
            case PostScriptOperator.DictionaryStart:
            {
                stack.Push(PostScriptMark.Instance);
                break;
            }
            case PostScriptOperator.Count:
            {
                stack.Push(new PostScriptInteger(stack.Count));
                break;
            }
            case PostScriptOperator.CountToMark:
            {
                stack.Push(new PostScriptInteger(stack.CountToMark()));
                break;
            }
            case PostScriptOperator.ClearToMark:
            {
                stack.ClearToMark();
                break;
            }
            // Output
            case PostScriptOperator.Stack:
            {
                PrintStack(stack, isSyntax: false);
                break;
            }
            case PostScriptOperator.Pstack:
            {
                PrintStack(stack, isSyntax: true);
                break;
            }
            case PostScriptOperator.PrintText:
            {
                PrintLine(stack.Pop(), isSyntax: false);
                break;
            }
            case PostScriptOperator.PrintSyntax:
            {
                PrintLine(stack.Pop(), isSyntax: true);
                break;
            }
            case PostScriptOperator.Print:
            {
                PrintOperator(stack);
                break;
            }
            case PostScriptOperator.Flush:
            {
                _output?.Flush();
                break;
            }
            // Numbers
            case PostScriptOperator.Add:
            {
                BinaryNumeric(stack, (left, right) => left + right);
                break;
            }
            case PostScriptOperator.Sub:
            {
                BinaryNumeric(stack, (left, right) => left - right);
                break;
            }
            case PostScriptOperator.Mul:
            {
                BinaryNumeric(stack, (left, right) => left * right);
                break;
            }
            case PostScriptOperator.Div:
            {
                BinaryNumeric(stack, (left, right) => left / right);
                break;
            }
            case PostScriptOperator.Mod:
            {
                BinaryNumeric(stack, (left, right) => left % right);
                break;
            }
            case PostScriptOperator.Min:
            {
                BinaryNumeric(stack, (left, right) => (left <= right) ? left : right);
                break;
            }
            case PostScriptOperator.Max:
            {
                BinaryNumeric(stack, (left, right) => (left >= right) ? left : right);
                break;
            }
            case PostScriptOperator.Idiv:
            {
                IntegerDivideOperator(stack);
                break;
            }
            case PostScriptOperator.Bitshift:
            {
                stack.Ensure(2);
                int shift = stack.PopInteger();
                int value = stack.PopInteger();
                stack.Push(new PostScriptInteger(PostScriptMath.Shift(value, shift)));
                break;
            }
            case PostScriptOperator.Abs:
            {
                UnaryNumeric(stack, PostScriptMath.Absolute, MathF.Abs);
                break;
            }
            case PostScriptOperator.Neg:
            {
                stack.Push(-stack.PopOfType<PostScriptNumber>());
                break;
            }
            case PostScriptOperator.Floor:
            {
                UnaryNumeric(stack, value => value, MathF.Floor);
                break;
            }
            case PostScriptOperator.Ceiling:
            {
                UnaryNumeric(stack, value => value, MathF.Ceiling);
                break;
            }
            case PostScriptOperator.Round:
            {
                UnaryNumeric(stack, value => value, PostScriptMath.Round);
                break;
            }
            case PostScriptOperator.Truncate:
            {
                UnaryNumeric(stack, value => value, MathF.Truncate);
                break;
            }
            case PostScriptOperator.Sqrt:
            {
                UnaryReal(stack, SquareRoot);
                break;
            }
            case PostScriptOperator.Sin:
            {
                UnaryReal(stack, angle => MathF.Sin(angle * MathF.PI / 180f));
                break;
            }
            case PostScriptOperator.Cos:
            {
                UnaryReal(stack, angle => MathF.Cos(angle * MathF.PI / 180f));
                break;
            }
            case PostScriptOperator.Atan:
            {
                BinaryReal(stack, ArcTangent);
                break;
            }
            case PostScriptOperator.Exp:
            {
                BinaryReal(stack, MathF.Pow);
                break;
            }
            case PostScriptOperator.Ln:
            {
                UnaryReal(stack, value => MathF.Log(EnsurePositive(value)));
                break;
            }
            case PostScriptOperator.Log:
            {
                UnaryReal(stack, value => MathF.Log10(EnsurePositive(value)));
                break;
            }
            case PostScriptOperator.Srand:
            {
                _random.SetSeed(stack.PopInteger());
                break;
            }
            case PostScriptOperator.Rrand:
            {
                stack.Push(new PostScriptInteger(_random.State));
                break;
            }
            case PostScriptOperator.Rand:
            {
                stack.Push(new PostScriptInteger(_random.Next()));
                break;
            }
            // Comparison and logic
            case PostScriptOperator.Eq:
            {
                BinaryRelational(stack, (left, right) => left == right);
                break;
            }
            case PostScriptOperator.Ne:
            {
                BinaryRelational(stack, (left, right) => left != right);
                break;
            }
            case PostScriptOperator.Gt:
            {
                BinaryRelational(stack, (left, right) => left > right);
                break;
            }
            case PostScriptOperator.Ge:
            {
                BinaryRelational(stack, (left, right) => left >= right);
                break;
            }
            case PostScriptOperator.Lt:
            {
                BinaryRelational(stack, (left, right) => left < right);
                break;
            }
            case PostScriptOperator.Le:
            {
                BinaryRelational(stack, (left, right) => left <= right);
                break;
            }
            case PostScriptOperator.And:
            {
                BinaryLogical(stack, (left, right) => left & right);
                break;
            }
            case PostScriptOperator.Or:
            {
                BinaryLogical(stack, (left, right) => left | right);
                break;
            }
            case PostScriptOperator.Xor:
            {
                BinaryLogical(stack, (left, right) => left ^ right);
                break;
            }
            case PostScriptOperator.Not:
            {
                stack.Push(!stack.Pop());
                break;
            }
            // Control
            case PostScriptOperator.Exec:
            {
                ExecuteObject(stack.Pop(), state);
                break;
            }
            case PostScriptOperator.If:
            {
                IfOperator(state);
                break;
            }
            case PostScriptOperator.IfElse:
            {
                IfElseOperator(state);
                break;
            }
            case PostScriptOperator.For:
            {
                ForLoopOperator(state);
                break;
            }
            case PostScriptOperator.ForAll:
            {
                ForAllOperator(state);
                break;
            }
            case PostScriptOperator.Repeat:
            {
                RepeatOperator(state);
                break;
            }
            case PostScriptOperator.Loop:
            {
                LoopOperator(state);
                break;
            }
            case PostScriptOperator.Exit:
            {
                ExitOperator(state);
                break;
            }
            case PostScriptOperator.CountExecStack:
            {
                stack.Push(new PostScriptInteger(state.ExecutedObjects.Count));
                break;
            }
            case PostScriptOperator.ExecStack:
            {
                StoreObjects(stack, state.ExecutedObjects.ToArray());
                break;
            }
            case PostScriptOperator.HandleError:
            {
                HandleErrorOperator();
                break;
            }
            case PostScriptOperator.RecordError:
            {
                RecordErrorOperator(state);
                break;
            }
            case PostScriptOperator.Stop:
            {
                state.Status = PostScriptExecutionStatus.Stop;
                break;
            }
            case PostScriptOperator.Quit:
            {
                state.Status = PostScriptExecutionStatus.Quit;
                break;
            }
            case PostScriptOperator.Stopped:
            {
                StoppedOperator(state);
                break;
            }
            case PostScriptOperator.Bind:
            {
                BindOperator(state);
                break;
            }
            // Arrays, strings and dictionaries
            case PostScriptOperator.Array:
            {
                stack.Push(state.Allocate(new PostScriptArray(PopLength(stack))));
                break;
            }
            case PostScriptOperator.ArrayEnd:
            {
                stack.Push(CreateArray(stack.PopToMark(), state));
                break;
            }
            case PostScriptOperator.String:
            {
                stack.Push(state.Allocate(new PostScriptString(new byte[PopLength(stack)])));
                break;
            }
            case PostScriptOperator.Dict:
            {
                stack.Push(state.Allocate(new PostScriptDictionary(stack.PopNonNegativeInteger())));
                break;
            }
            case PostScriptOperator.DictionaryEnd:
            {
                DictionaryEndOperator(state);
                break;
            }
            case PostScriptOperator.Get:
            {
                GetOperator(stack);
                break;
            }
            case PostScriptOperator.Put:
            {
                PutOperator(stack);
                break;
            }
            case PostScriptOperator.Length:
            {
                LengthOperator(stack);
                break;
            }
            case PostScriptOperator.MaxLength:
            {
                PostScriptDictionary dictionary = stack.PopReadable<PostScriptDictionary>();
                stack.Push(new PostScriptInteger(dictionary.Capacity));
                break;
            }
            case PostScriptOperator.Known:
            {
                KnownOperator(stack);
                break;
            }
            // Dictionary stack
            case PostScriptOperator.Begin:
            {
                state.Dictionaries.Push(stack.PopReadable<PostScriptDictionary>());
                break;
            }
            case PostScriptOperator.End:
            {
                state.Dictionaries.Pop();
                break;
            }
            case PostScriptOperator.Def:
            {
                DefOperator(state);
                break;
            }
            case PostScriptOperator.Store:
            {
                StoreOperator(state);
                break;
            }
            case PostScriptOperator.Undef:
            {
                UndefOperator(stack);
                break;
            }
            case PostScriptOperator.ClearDictStack:
            {
                state.Dictionaries.Clear();
                break;
            }
            case PostScriptOperator.Load:
            {
                LoadOperator(state);
                break;
            }
            case PostScriptOperator.Where:
            {
                WhereOperator(state);
                break;
            }
            case PostScriptOperator.CountDictStack:
            {
                stack.Push(new PostScriptInteger(state.Dictionaries.Count));
                break;
            }
            case PostScriptOperator.DictStack:
            {
                StoreObjects(stack, state.Dictionaries.ToArray());
                break;
            }
            case PostScriptOperator.CurrentDict:
            {
                PostScriptDictionary dictionary = state.Dictionaries.Peek();
                dictionary.EnsureAccess(PostScriptAccessOperation.Read);
                stack.Push(dictionary);
                break;
            }
            case PostScriptOperator.InternalDict:
            {
                InternalDictOperator(state);
                break;
            }
            // Parts of strings and arrays
            case PostScriptOperator.GetInterval:
            {
                GetIntervalOperator(stack);
                break;
            }
            case PostScriptOperator.PutInterval:
            {
                PutIntervalOperator(stack);
                break;
            }
            case PostScriptOperator.Search:
            {
                SearchOperator(stack);
                break;
            }
            case PostScriptOperator.AnchorSearch:
            {
                AnchorSearchOperator(stack);
                break;
            }
            case PostScriptOperator.Token:
            {
                TokenOperator(state);
                break;
            }
            // Whole arrays and packed arrays
            case PostScriptOperator.Aload:
            {
                LoadElementsOperator(stack);
                break;
            }
            case PostScriptOperator.Astore:
            {
                StoreElementsOperator(stack);
                break;
            }
            case PostScriptOperator.PackedArray:
            {
                PackedArrayOperator(state);
                break;
            }
            case PostScriptOperator.SetPacking:
            {
                state.ArrayPacking = stack.PopOfType<PostScriptBoolean>().BooleanValue;
                break;
            }
            case PostScriptOperator.CurrentPacking:
            {
                stack.Push(new PostScriptBoolean(state.ArrayPacking));
                break;
            }
            // Types and access
            case PostScriptOperator.Type:
            {
                stack.Push(GetTypeName(stack.Pop()));
                break;
            }
            case PostScriptOperator.Cvn:
            {
                ConvertToNameOperator(stack);
                break;
            }
            case PostScriptOperator.Cvs:
            {
                ConvertToStringOperator(stack);
                break;
            }
            case PostScriptOperator.Cvrs:
            {
                ConvertToRadixStringOperator(stack);
                break;
            }
            case PostScriptOperator.Cvlit:
            {
                stack.Push(stack.Pop().WithExecutable(isExecutable: false));
                break;
            }
            case PostScriptOperator.Xcheck:
            {
                stack.Push(new PostScriptBoolean(stack.Pop().IsExecutable));
                break;
            }
            case PostScriptOperator.Rcheck:
            {
                ReadCheckOperator(stack);
                break;
            }
            case PostScriptOperator.Wcheck:
            {
                WriteCheckOperator(stack);
                break;
            }
            case PostScriptOperator.Cvi:
            {
                stack.Push(new PostScriptInteger((int)PopNumberOrString(stack)));
                break;
            }
            case PostScriptOperator.Cvr:
            {
                stack.Push(new PostScriptReal(PopNumberOrString(stack).Number));
                break;
            }
            case PostScriptOperator.Cvx:
            {
                stack.Push(stack.Pop().WithExecutable(isExecutable: true));
                break;
            }
            case PostScriptOperator.ReadOnly:
            {
                ReduceAccess(stack, PostScriptAccess.ReadOnly);
                break;
            }
            case PostScriptOperator.ExecuteOnly:
            {
                ReduceAccess(stack, PostScriptAccess.ExecuteOnly);
                break;
            }
            case PostScriptOperator.NoAccess:
            {
                ReduceAccess(stack, PostScriptAccess.NoAccess);
                break;
            }
            // Memory
            case PostScriptOperator.Save:
            {
                stack.Push(state.Save());
                break;
            }
            case PostScriptOperator.Restore:
            {
                state.Restore(stack.PopOfType<PostScriptSave>());
                break;
            }
            case PostScriptOperator.SetGlobal:
            case PostScriptOperator.SetShared:
            {
                state.SetGlobalAllocation(stack.PopOfType<PostScriptBoolean>().BooleanValue);
                break;
            }
            case PostScriptOperator.CurrentGlobal:
            case PostScriptOperator.CurrentShared:
            {
                stack.Push(new PostScriptBoolean(state.IsGlobalAllocation));
                break;
            }
            case PostScriptOperator.Gcheck:
            case PostScriptOperator.Scheck:
            {
                stack.Push(new PostScriptBoolean(stack.Pop().IsGlobal));
                break;
            }
            case PostScriptOperator.VmStatus:
            {
                MemoryStatusOperator(state);
                break;
            }
            case PostScriptOperator.VmReclaim:
            {
                ReclaimMemoryOperator(state);
                break;
            }
            case PostScriptOperator.SetVmThreshold:
            {
                SetMemoryThresholdOperator(state);
                break;
            }
            case PostScriptOperator.DefineUserObject:
            {
                DefineUserObjectOperator(state);
                break;
            }
            case PostScriptOperator.UndefineUserObject:
            {
                UndefineUserObjectOperator(state);
                break;
            }
            case PostScriptOperator.ExecUserObject:
            {
                ExecuteUserObjectOperator(state);
                break;
            }
            // System
            case PostScriptOperator.RealTime:
            {
                stack.Push(new PostScriptInteger(Environment.TickCount));
                break;
            }
            case PostScriptOperator.UserTime:
            {
                stack.Push(new PostScriptInteger(unchecked((int)_clock.ElapsedMilliseconds)));
                break;
            }
            case PostScriptOperator.SetUserParams:
            {
                SetUserParametersOperator(state);
                break;
            }
            case PostScriptOperator.CurrentUserParams:
            {
                CurrentUserParametersOperator(state);
                break;
            }
            // Graphics state
            case PostScriptOperator.Gsave:
            {
                state.Graphics.Save();
                break;
            }
            case PostScriptOperator.Grestore:
            {
                state.Graphics.Restore();
                break;
            }
            case PostScriptOperator.GrestoreAll:
            {
                state.Graphics.RestoreAll();
                break;
            }
            // Matrices
            case PostScriptOperator.Matrix:
            {
                MatrixOperator(state);
                break;
            }
            case PostScriptOperator.IdentMatrix:
            {
                FillMatrixOperator(stack, PdfMatrix.Identity);
                break;
            }
            case PostScriptOperator.DefaultMatrix:
            {
                FillMatrixOperator(stack, PostScriptGraphicsState.DefaultMatrix);
                break;
            }
            case PostScriptOperator.CurrentMatrix:
            {
                FillMatrixOperator(stack, state.Graphics.Current.Matrix);
                break;
            }
            case PostScriptOperator.SetMatrix:
            {
                state.Graphics.Current.Matrix = PopMatrix(stack);
                break;
            }
            case PostScriptOperator.InitMatrix:
            {
                state.Graphics.Current.Matrix = PostScriptGraphicsState.DefaultMatrix;
                break;
            }
            case PostScriptOperator.Concat:
            {
                ConcatOperator(state);
                break;
            }
            case PostScriptOperator.ConcatMatrix:
            {
                ConcatMatrixOperator(stack);
                break;
            }
            case PostScriptOperator.InvertMatrix:
            {
                InvertMatrixOperator(stack);
                break;
            }
            case PostScriptOperator.Translate:
            {
                TranslateOperator(state);
                break;
            }
            case PostScriptOperator.Scale:
            {
                ScaleOperator(state);
                break;
            }
            case PostScriptOperator.Rotate:
            {
                RotateOperator(state);
                break;
            }
            case PostScriptOperator.Transform:
            {
                TransformOperator(state, isInverse: false, isDistance: false);
                break;
            }
            case PostScriptOperator.Dtransform:
            {
                TransformOperator(state, isInverse: false, isDistance: true);
                break;
            }
            case PostScriptOperator.Itransform:
            {
                TransformOperator(state, isInverse: true, isDistance: false);
                break;
            }
            case PostScriptOperator.Idtransform:
            {
                TransformOperator(state, isInverse: true, isDistance: true);
                break;
            }
            // Files
            case PostScriptOperator.CurrentFile:
            {
                stack.Push(state.ExecutedObjects.FindFile());
                break;
            }
            case PostScriptOperator.CloseFile:
            {
                CloseFileOperator(stack);
                break;
            }
            case PostScriptOperator.Read:
            {
                ReadOperator(stack);
                break;
            }
            case PostScriptOperator.ReadString:
            {
                ReadStringOperator(stack);
                break;
            }
            case PostScriptOperator.ReadHexString:
            {
                ReadHexStringOperator(stack);
                break;
            }
            case PostScriptOperator.ReadLine:
            {
                ReadLineOperator(stack);
                break;
            }
            case PostScriptOperator.Eexec:
            {
                EexecOperator(state);
                break;
            }
            // Resources
            case PostScriptOperator.FindResource:
            {
                ExecuteResourceProcedure(PostScriptResourceKeys.FindResource, state);
                break;
            }
            case PostScriptOperator.FindFont:
            {
                FindFontOperator(state);
                break;
            }
            case PostScriptOperator.FindEncoding:
            {
                FindEncodingOperator(state);
                break;
            }
            case PostScriptOperator.DefineFont:
            {
                DefineFontOperator(state);
                break;
            }
            case PostScriptOperator.UndefineFont:
            {
                UndefineFontOperator(state);
                break;
            }
            case PostScriptOperator.DefineResource:
            {
                DefineResourceOperator(state);
                break;
            }
            case PostScriptOperator.UndefineResource:
            {
                ExecuteResourceProcedure(PostScriptResourceKeys.UndefineResource, state);
                break;
            }
            case PostScriptOperator.ResourceStatus:
            {
                ExecuteResourceProcedure(PostScriptResourceKeys.ResourceStatus, state);
                break;
            }
            case PostScriptOperator.ResourceForAll:
            {
                // Unlike the other resource operators, this one does not bring back the stacks after an error.
                ExecuteCategoryProcedure(PostScriptResourceKeys.ResourceForAll, state);
                break;
            }
            case PostScriptOperator.DefineInstance:
            {
                DefineInstanceOperator(state);
                break;
            }
            case PostScriptOperator.UndefineInstance:
            {
                UndefineInstanceOperator(state);
                break;
            }
            case PostScriptOperator.FindInstance:
            {
                FindInstanceOperator(state);
                break;
            }
            case PostScriptOperator.InstanceStatus:
            {
                InstanceStatusOperator(state);
                break;
            }
            case PostScriptOperator.InstanceForAll:
            {
                InstanceForAllOperator(state);
                break;
            }
            default:
            {
                throw new InvalidOperationException("Unknown operator: " + operation);
            }
        }
    }
}
