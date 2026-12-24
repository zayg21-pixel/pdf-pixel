using System;

namespace PdfPixel.PostScript.Tokens;

/// <summary>
/// Base class for PostScript tokens.
/// Provides equality and relational operator support for applicable derived types.
/// </summary>
public abstract class PostScriptToken : IEquatable<PostScriptToken>
{
    /// <summary>
    /// Access level for this token.
    /// </summary>
    public virtual PostScriptAccess AccessLevel { get; private protected set; }

    /// <summary>
    /// Gets whether the object is executable. A literal object is always data.
    /// </summary>
    public bool IsExecutable { get; private protected set; }

    /// <summary>
    /// Gets whether global objects can hold this one: it is a simple object or its value is in global memory.
    /// </summary>
    public virtual bool IsGlobal => true;

    /// <summary>
    /// Performs a comparison (like IComparable) returning negative for less, zero for equal, positive for greater.
    /// Implementations must throw <see cref="PostScriptException"/> if comparison with the supplied token type is not supported.
    /// </summary>
    /// <param name="other">Other token.</param>
    /// <returns>Comparison result.</returns>
    public virtual int CompareToToken(PostScriptToken? other) => throw new PostScriptException(PostScriptError.TypeCheck, "objects cannot be compared: " + this + ", " + other);

    /// <summary>
    /// Logical AND (boolean) or bitwise AND (integral numeric). Override in supported types.
    /// </summary>
    public virtual PostScriptToken? LogicalAnd(PostScriptToken? other) => throw new PostScriptException(PostScriptError.TypeCheck, "AND not supported for the object: " + this);

    /// <summary>
    /// Logical OR (boolean) or bitwise OR (integral numeric). Override in supported types.
    /// </summary>
    public virtual PostScriptToken? LogicalOr(PostScriptToken? other) => throw new PostScriptException(PostScriptError.TypeCheck, "OR not supported for the object: " + this);

    /// <summary>
    /// Logical XOR (boolean) or bitwise XOR (integral numeric). Override in supported types.
    /// </summary>
    public virtual PostScriptToken? LogicalXor(PostScriptToken? other) => throw new PostScriptException(PostScriptError.TypeCheck, "XOR not supported for the object: " + this);

    /// <summary>
    /// Logical NOT (boolean) or bitwise complement (integral numeric). Override in supported types.
    /// </summary>
    public virtual PostScriptToken LogicalNot() => throw new PostScriptException(PostScriptError.TypeCheck, "NOT not supported for the object: " + this);

    /// <summary>
    /// Returns this object with its access reduced. A stricter level it already has is kept.
    /// </summary>
    /// <param name="access">New access level.</param>
    /// <returns>The object, sharing its value with this one.</returns>
    public virtual PostScriptToken WithAccess(PostScriptAccess access)
    {
        if (access <= AccessLevel)
        {
            return this;
        }

        var token = (PostScriptToken)MemberwiseClone();
        token.AccessLevel = access;

        return token;
    }

    /// <summary>
    /// Returns the executable or the literal form of this object.
    /// </summary>
    /// <param name="isExecutable">True for the executable form.</param>
    /// <returns>The object, sharing its value with this one.</returns>
    public virtual PostScriptToken WithExecutable(bool isExecutable)
    {
        if (isExecutable == IsExecutable)
        {
            return this;
        }

        var token = (PostScriptToken)MemberwiseClone();
        token.IsExecutable = isExecutable;

        return token;
    }

    /// <summary>
    /// Ensures the requested access operation is permitted for this token's current <see cref="AccessLevel"/>.
    /// Throws <see cref="PostScriptException"/> if the operation is not allowed.
    /// Normal: all operations permitted.
    /// ReadOnly: Read permitted; Modify prohibited; Execute permitted only for procedures (caller decides applicability).
    /// ExecuteOnly: Execute permitted (for procedures); Read and Modify prohibited.
    /// NoAccess: All operations prohibited.
    /// </summary>
    /// <param name="operationType">Requested access operation.</param>
    public void EnsureAccess(PostScriptAccessOperation operationType)
    {
        switch (AccessLevel)
        {
            case PostScriptAccess.Normal:
            {
                return;
            }
            case PostScriptAccess.ReadOnly:
            {
                if (operationType == PostScriptAccessOperation.Modify)
                {
                    throw new PostScriptException(PostScriptError.InvalidAccess, "read-only object cannot be modified: " + this);
                }

                return;
            }
            case PostScriptAccess.ExecuteOnly:
            {
                if (operationType != PostScriptAccessOperation.Execute)
                {
                    throw new PostScriptException(PostScriptError.InvalidAccess, "execute-only object cannot be read or modified: " + GetType().Name);
                }

                return;
            }
            case PostScriptAccess.NoAccess:
            {
                throw new PostScriptException(PostScriptError.InvalidAccess, "object without access: " + GetType().Name);
            }
            default:
            {
                throw new InvalidOperationException("Unknown access level.");
            }
        }
    }

    /// <summary>
    /// Retrieve a value from a composite PostScript object (array, string, dictionary) given an index or key token.
    /// Base implementation throws; derived composite types override.
    /// </summary>
    /// <param name="keyOrIndex">Index (numeric) for arrays/strings or literal name for dictionaries.</param>
    /// <returns>The retrieved element token.</returns>
    /// <exception cref="PostScriptException">Always thrown in base class.</exception>
    public virtual PostScriptToken GetValue(PostScriptToken keyOrIndex) => throw new PostScriptException(PostScriptError.TypeCheck, "object has no elements: " + this);

    /// <summary>
    /// Set a value within a composite PostScript object. Base implementation throws; overrides will validate
    /// access rights, key/index validity, and perform assignment. Provided as a hook for implementing universal put logic.
    /// </summary>
    /// <param name="keyOrIndex">Index (numeric) or literal name key.</param>
    /// <param name="value">Value token to assign.</param>
    /// <exception cref="PostScriptException">Always thrown in base class.</exception>
    public virtual void SetValue(PostScriptToken keyOrIndex, PostScriptToken value) => throw new PostScriptException(PostScriptError.TypeCheck, "object has no elements: " + this);

    /// <summary>
    /// Determines whether this token is equal to another token of the same concrete type.
    /// Each derived type defines the equality semantics appropriate for its PostScript type.
    /// </summary>
    /// <param name="other">The token to compare against.</param>
    /// <returns>True if the tokens are considered equal; otherwise false.</returns>
    public abstract bool EqualsToken(PostScriptToken other);

    /// <summary>
    /// Determines whether this token is equal to <paramref name="other"/> by delegating to <see cref="EqualsToken"/>.
    /// Returns false when <paramref name="other"/> is null.
    /// </summary>
    /// <param name="other">The token to compare against.</param>
    /// <returns>True if the tokens are considered equal; otherwise false.</returns>
    public bool Equals(PostScriptToken? other)
    {
        if (ReferenceEquals(null, other))
        {
            return false;
        }

        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return EqualsToken(other);
    }

    /// <summary>
    /// Determines whether this token is equal to <paramref name="obj"/> by casting to <see cref="PostScriptToken"/> and delegating to <see cref="Equals(PostScriptToken?)"/>.
    /// </summary>
    /// <param name="obj">The object to compare against.</param>
    /// <returns>True if <paramref name="obj"/> is an equal <see cref="PostScriptToken"/>; otherwise false.</returns>
    public override bool Equals(object? obj) => Equals(obj as PostScriptToken);

    /// <summary>
    /// Returns true when <paramref name="left"/> and <paramref name="right"/> are equal according to their token equality semantics.
    /// </summary>
    public static bool operator ==(PostScriptToken? left, PostScriptToken? right)
    {
        if (ReferenceEquals(left, right))
        {
            return true;
        }

        return left?.Equals(right) ?? false;
    }

    /// <summary>
    /// Returns true when <paramref name="left"/> and <paramref name="right"/> are not equal.
    /// </summary>
    public static bool operator !=(PostScriptToken? left, PostScriptToken? right) => !(left == right);

    /// <summary>
    /// Returns true when <paramref name="left"/> is greater than <paramref name="right"/> according to <see cref="CompareToToken"/>.
    /// </summary>
    public static bool operator >(PostScriptToken? left, PostScriptToken? right) => left?.CompareToToken(right) > 0;

    /// <summary>
    /// Returns true when <paramref name="left"/> is less than <paramref name="right"/> according to <see cref="CompareToToken"/>.
    /// </summary>
    public static bool operator <(PostScriptToken? left, PostScriptToken? right) => left?.CompareToToken(right) < 0;

    /// <summary>
    /// Returns true when <paramref name="left"/> is greater than or equal to <paramref name="right"/> according to <see cref="CompareToToken"/>.
    /// </summary>
    public static bool operator >=(PostScriptToken? left, PostScriptToken? right) => left?.CompareToToken(right) >= 0;

    /// <summary>
    /// Returns true when <paramref name="left"/> is less than or equal to <paramref name="right"/> according to <see cref="CompareToToken"/>.
    /// </summary>
    public static bool operator <=(PostScriptToken? left, PostScriptToken? right) => left?.CompareToToken(right) <= 0;

    /// <summary>
    /// Applies the PostScript 'and' operator by calling <see cref="LogicalAnd"/> on <paramref name="left"/>.
    /// </summary>
    public static PostScriptToken operator &(PostScriptToken left, PostScriptToken right) => left?.LogicalAnd(right) ?? throw new ArgumentNullException(nameof(left));

    /// <summary>
    /// Applies the PostScript 'or' operator by calling <see cref="LogicalOr"/> on <paramref name="left"/>.
    /// </summary>
    public static PostScriptToken operator |(PostScriptToken left, PostScriptToken right) => left?.LogicalOr(right) ?? throw new ArgumentNullException(nameof(left));

    /// <summary>
    /// Applies the PostScript 'xor' operator by calling <see cref="LogicalXor"/> on <paramref name="left"/>.
    /// </summary>
    public static PostScriptToken operator ^(PostScriptToken left, PostScriptToken? right) => left?.LogicalXor(right) ?? throw new ArgumentNullException(nameof(left));

    /// <summary>
    /// Applies the PostScript 'not' operator by calling <see cref="LogicalNot"/> on <paramref name="operand"/>.
    /// </summary>
    public static PostScriptToken operator !(PostScriptToken operand) => operand?.LogicalNot() ?? throw new ArgumentNullException(nameof(operand));

    /// <summary>
    /// Returns a hash code for this token. Derived types must provide an implementation consistent with their <see cref="EqualsToken"/> semantics.
    /// </summary>
    public override abstract int GetHashCode();

    /// <summary>
    /// Returns a diagnostic string representation of the token.
    /// Derived types override this for specific formatting.
    /// </summary>
    public override string ToString() => GetType().Name;
}
