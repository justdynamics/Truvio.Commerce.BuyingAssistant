namespace Truvio.Commerce.BuyingAssistant.Core;

/// <summary>Cuts a text at a number of UTF-16 units without splitting a character that takes two of them.</summary>
internal static class StringCut
{
    /// <summary>
    /// The first <paramref name="max"/> units of <paramref name="s"/>, one fewer when the last kept unit
    /// is a high surrogate (the first half of an emoji or another character outside the basic plane).
    /// </summary>
    public static string First(string s, int max)
    {
        if (s.Length <= max) return s;
        if (max > 0 && char.IsHighSurrogate(s[max - 1])) max--;
        return s[..max];
    }
}
