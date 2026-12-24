namespace PdfPixel.PostScript;

/// <summary>
/// Random number generator of the rand, srand and rrand operators.
/// </summary>
internal sealed class PostScriptRandom
{
    // Lehmer generator with modulus 2147483647, computed by Schrage's method to stay in the integer range.
    private const int Multiplier = 16807;
    private const int Quotient = int.MaxValue / Multiplier;
    private const int Remainder = int.MaxValue % Multiplier;

    /// <summary>
    /// Gets the current state, which as a seed continues the sequence from the current position.
    /// </summary>
    public int State { get; private set; } = 1;

    /// <summary>
    /// Starts the sequence of the specified seed.
    /// </summary>
    /// <param name="seed">Any integer.</param>
    public void SetSeed(int seed)
    {
        int state = seed & int.MaxValue;

        // The generator never leaves these two states.
        State = (state == 0 || state == int.MaxValue) ? 1 : state;
    }

    /// <summary>
    /// Returns the next number of the sequence.
    /// </summary>
    /// <returns>A positive integer.</returns>
    public int Next()
    {
        int next = (Multiplier * (State % Quotient)) - (Remainder * (State / Quotient));
        State = (next > 0) ? next : next + int.MaxValue;

        return State;
    }
}
