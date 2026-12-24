using PdfPixel.PostScript.Stacks;
using PdfPixel.PostScript.Tokens;
using System;
using System.Collections.Generic;

namespace PdfPixel.PostScript;

public partial class PostScriptEvaluator
{
    private const int LanguageLevel = 3;

    // Programs convert it to a number, 3010 and higher stand for LanguageLevel 3.
    private const string Version = "3010";
    private const string Product = "PdfPixel";
    private const int Revision = 1;
    private const int SerialNumber = 0;

    private const string JobNameKey = "JobName";
    private const string MaximumExecutionStackKey = "MaxExecStack";
    private const string MemoryReclaimKey = "VMReclaim";
    private const string MemoryThresholdKey = "VMThreshold";

    private const int MaximumJobNameLength = 100;

    private void DefineSystemValues()
    {
        _systemDict.SetValue("languagelevel", new PostScriptInteger(LanguageLevel));
        _systemDict.SetValue("version", CreateSystemText(Version));
        _systemDict.SetValue("product", CreateSystemText(Product));
        _systemDict.SetValue("revision", new PostScriptInteger(Revision));
        _systemDict.SetValue("serialnumber", new PostScriptInteger(SerialNumber));
    }

    /// <summary>
    /// Creates the user parameters of the PostScript Language Reference, Table C.1, with their default values.
    /// The limits of caches are 0, as there are no caches.
    /// </summary>
    private static PostScriptDictionary CreateUserParameters()
    {
        PostScriptDictionary parameters = new();

        parameters.SetValue("AccurateScreens", new PostScriptBoolean(false));
        parameters.SetValue("HalftoneMode", new PostScriptInteger(0));
        parameters.SetValue("IdiomRecognition", new PostScriptBoolean(false));
        parameters.SetValue(JobNameKey, CreateSystemText(string.Empty));
        parameters.SetValue("MaxDictStack", new PostScriptInteger(int.MaxValue));
        parameters.SetValue(MaximumExecutionStackKey, new PostScriptInteger(PostScriptExecutionStack.MaximumCount));
        parameters.SetValue("MaxFontItem", new PostScriptInteger(0));
        parameters.SetValue("MaxFormItem", new PostScriptInteger(0));
        parameters.SetValue("MaxLocalVM", new PostScriptInteger(int.MaxValue));
        parameters.SetValue("MaxOpStack", new PostScriptInteger(int.MaxValue));
        parameters.SetValue("MaxPatternItem", new PostScriptInteger(0));
        parameters.SetValue("MaxScreenItem", new PostScriptInteger(0));
        parameters.SetValue("MaxSuperScreen", new PostScriptInteger(0));
        parameters.SetValue("MaxUPathItem", new PostScriptInteger(0));
        parameters.SetValue("MinFontCompress", new PostScriptInteger(0));
        parameters.SetValue(MemoryReclaimKey, new PostScriptInteger(0));
        parameters.SetValue(MemoryThresholdKey, new PostScriptInteger(DefaultMemoryThreshold));

        return parameters;
    }

    /// <summary>
    /// Creates a string every program can read and store, and none can change.
    /// </summary>
    private static PostScriptToken CreateSystemText(string text)
    {
        PostScriptString systemText = PostScriptString.FromText(text);
        systemText.SharedValue.IsGlobal = true;

        return systemText.WithAccess(PostScriptAccess.ReadOnly);
    }

    private static void CurrentUserParametersOperator(PostScriptExecutionState state)
    {
        PostScriptDictionary parameters = state.Allocate(new PostScriptDictionary());
        parameters.CopyFrom(state.UserParameters);

        state.Stack.Push(parameters);
    }

    /// <summary>
    /// Changes the parameters a dictionary holds, all of them or, when one has an invalid value, none.
    /// </summary>
    private static void SetUserParametersOperator(PostScriptExecutionState state)
    {
        PostScriptDictionary changes = state.Stack.PopReadable<PostScriptDictionary>();
        PostScriptDictionary validChanges = new();

        foreach (KeyValuePair<PostScriptToken, PostScriptToken> entry in changes.Entries)
        {
            PostScriptToken? currentValue = state.UserParameters.Find(entry.Key);

            // Unknown parameters are ignored.
            if (currentValue != null && entry.Key is PostScriptLiteralName key)
            {
                validChanges.SetValue(key, GetParameterValue(key.Name, entry.Value, currentValue));
            }
        }

        state.UserParameters.CopyFrom(validChanges);
    }

    /// <summary>
    /// Returns the value a user parameter gets when a program sets it.
    /// </summary>
    private static PostScriptToken GetParameterValue(string key, PostScriptToken value, PostScriptToken currentValue)
    {
        if (value.GetType() != currentValue.GetType())
        {
            throw new PostScriptException(PostScriptError.TypeCheck, "wrong type of the user parameter " + key + ": " + value);
        }

        switch (key)
        {
            case JobNameKey:
            {
                return CreateJobName((PostScriptString)value);
            }
            case MaximumExecutionStackKey:
            {
                // The limit is fixed, so it is the nearest value to any other.
                return currentValue;
            }
            case MemoryReclaimKey:
            {
                int mode = ((PostScriptInteger)value).IntegerValue;
                return new PostScriptInteger(Math.Min(Math.Max(mode, MinimumReclaimMode), 0));
            }
            case MemoryThresholdKey:
            {
                return CreateMemoryThreshold(((PostScriptInteger)value).IntegerValue);
            }
            default:
            {
                return value;
            }
        }
    }

    // A null character ends the string.
    private static PostScriptToken CreateJobName(PostScriptString value)
    {
        value.EnsureAccess(PostScriptAccessOperation.Read);

        string text = value.ToText();
        int nullIndex = text.IndexOf('\0');
        int length = Math.Min((nullIndex < 0) ? text.Length : nullIndex, MaximumJobNameLength);

        return CreateSystemText(text.Substring(0, length));
    }
}
