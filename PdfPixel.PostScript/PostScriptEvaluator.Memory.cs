using PdfPixel.PostScript.Names;
using PdfPixel.PostScript.Stacks;
using PdfPixel.PostScript.Tokens;

namespace PdfPixel.PostScript;

public partial class PostScriptEvaluator
{
    private const string UserObjectsKey = "UserObjects";

    // Operands of vmreclaim: from no automatic collection to an immediate one.
    private const int MinimumReclaimMode = -2;
    private const int MaximumReclaimMode = 2;

    // Operand of setvmthreshold that brings back the default threshold.
    private const int ResetMemoryThreshold = -1;
    private const int DefaultMemoryThreshold = 1000000;

    /// <summary>
    /// Pushes the save depth, the used and the available memory. The runtime manages memory, so nothing counts as used.
    /// </summary>
    private static void MemoryStatusOperator(PostScriptExecutionState state)
    {
        state.Stack.Push(new PostScriptInteger(state.SaveDepth));
        state.Stack.Push(new PostScriptInteger(0));
        state.Stack.Push(new PostScriptInteger(int.MaxValue));
    }

    /// <summary>
    /// Sets the user parameter of the collection mode. An immediate collection does nothing a program can see.
    /// </summary>
    private static void ReclaimMemoryOperator(PostScriptExecutionState state)
    {
        int mode = state.Stack.PopInteger();

        if (mode < MinimumReclaimMode || mode > MaximumReclaimMode)
        {
            throw new PostScriptException(PostScriptError.RangeCheck, "unknown garbage collection mode: " + mode);
        }

        if (mode <= 0)
        {
            state.UserParameters.SetValue(PostScriptUserParameter.VMReclaim.ToLiteralName(), new PostScriptInteger(mode));
        }
    }

    private static void SetMemoryThresholdOperator(PostScriptExecutionState state)
    {
        PostScriptInteger threshold = CreateMemoryThreshold(state.Stack.PopInteger());
        state.UserParameters.SetValue(PostScriptUserParameter.VMThreshold.ToLiteralName(), threshold);
    }

    private static PostScriptInteger CreateMemoryThreshold(int threshold)
    {
        if (threshold < ResetMemoryThreshold)
        {
            throw new PostScriptException(PostScriptError.RangeCheck, "negative garbage collection threshold: " + threshold);
        }

        return new PostScriptInteger((threshold == ResetMemoryThreshold) ? DefaultMemoryThreshold : threshold);
    }

    private static void DefineUserObjectOperator(PostScriptExecutionState state)
    {
        state.Stack.Ensure(2);
        PostScriptToken value = state.Stack.Pop();
        int index = state.Stack.PopNonNegativeInteger();

        if (index >= MaximumLength)
        {
            throw new PostScriptException(PostScriptError.LimitCheck, "index of a user object too large: " + index);
        }

        PostScriptCollection? existingObjects = (state.UserDictionary.Find(UserObjectsKey) == null) ? null : GetUserObjects(state);

        if (existingObjects == null || existingObjects.Length <= index)
        {
            // The array is local in every allocation mode.
            PostScriptArray objects = new(index + 1);

            if (existingObjects != null)
            {
                objects.SetElements(existingObjects.Elements);
            }

            state.UserDictionary.SetValue(UserObjectsKey, objects);
        }

        GetUserObjects(state).SetValue(new PostScriptInteger(index), value);
    }

    private static void UndefineUserObjectOperator(PostScriptExecutionState state)
    {
        PostScriptToken index = state.Stack.Pop();
        GetUserObjects(state).SetValue(index, PostScriptNull.Instance);
    }

    private void ExecuteUserObjectOperator(PostScriptExecutionState state)
    {
        PostScriptToken index = state.Stack.Pop();
        ExecuteObject(GetUserObjects(state).GetValue(index), state);
    }

    private static PostScriptCollection GetUserObjects(PostScriptExecutionState state)
    {
        PostScriptToken objects = state.UserDictionary.GetValue(new PostScriptLiteralName(UserObjectsKey));

        return objects as PostScriptCollection
            ?? throw new PostScriptException(PostScriptError.TypeCheck, "UserObjects is not an array: " + objects);
    }
}
