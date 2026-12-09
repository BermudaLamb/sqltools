namespace SqlTools.SqlBreakdown.Utilities;

/// <summary>
/// Provides string utility methods for SQL operations.
/// </summary>
public static class StringUtils
{
    /// <summary>
    /// GetHashCode returns different results on 32 vs 64 bit - this func hardcodes the result from a 32 bit machine for common characters.
    /// For characters not in the hardcoded list, returns a consistent hash based on the character value.
    /// </summary>
    /// <param name="c">The character to hash.</param>
    /// <returns>A 32-bit hash code for the character.</returns>
    public static int GetHashCode32Bit(char c)
    {
        // Hardcoded hash values for common characters (from 32-bit implementation)
        return c switch
        {
            'a' => -842352705,
            'b' => -842352706,
            'c' => -842352707,
            'd' => -842352708,
            'e' => -842352709,
            'f' => -842352710,
            'g' => -842352711,
            'h' => -842352712,
            'i' => -842352713,
            'j' => -842352714,
            'k' => -842352715,
            'l' => -842352716,
            'm' => -842352717,
            'n' => -842352718,
            'o' => -842352719,
            'p' => -842352720,
            'q' => -842352721,
            'r' => -842352722,
            's' => -842352723,
            't' => -842352724,
            'u' => -842352725,
            'v' => -842352726,
            'w' => -842352727,
            'x' => -842352728,
            'y' => -842352729,
            'z' => -842352730,
            'A' => -842352673,
            'B' => -842352674,
            'C' => -842352675,
            'D' => -842352676,
            'E' => -842352677,
            'F' => -842352678,
            'G' => -842352679,
            'H' => -842352680,
            'I' => -842352681,
            'J' => -842352682,
            'K' => -842352683,
            'L' => -842352684,
            'M' => -842352685,
            'N' => -842352686,
            'O' => -842352687,
            'P' => -842352688,
            'Q' => -842352689,
            'R' => -842352690,
            'S' => -842352691,
            'T' => -842352692,
            'U' => -842352693,
            'V' => -842352694,
            'W' => -842352695,
            'X' => -842352696,
            'Y' => -842352697,
            'Z' => -842352698,
            '0' => -842352768,
            '1' => -842352767,
            '2' => -842352766,
            '3' => -842352765,
            '4' => -842352764,
            '5' => -842352763,
            '6' => -842352762,
            '7' => -842352761,
            '8' => -842352760,
            '9' => -842352759,
            ' ' => -842352737,
            '-' => -842352782,
            _ => -842352737 - (int)c // For any other character, use a consistent calculation
        };
    }
}

