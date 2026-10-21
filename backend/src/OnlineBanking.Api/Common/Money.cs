namespace OnlineBanking.Api.Common;

/// <summary>
/// Converts between the API's decimal amounts (12.34) and the database's integer minor units (1234).
/// Keeping the conversion in one place means rounding rules live in exactly one spot.
/// </summary>
public static class Money
{
    public static decimal ToMajor(long minor) => minor / 100m;

    /// <summary>Returns false if the amount has more than two decimal places or is out of range.</summary>
    public static bool TryToMinor(decimal major, out long minor)
    {
        minor = 0;
        var scaled = major * 100m;
        if (scaled != decimal.Truncate(scaled)) return false; // e.g. 10.005
        if (scaled > long.MaxValue || scaled < long.MinValue) return false;
        minor = (long)scaled;
        return true;
    }
}
