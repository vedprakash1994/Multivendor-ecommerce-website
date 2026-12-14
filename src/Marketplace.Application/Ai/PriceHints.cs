using System.Globalization;
using System.Text.RegularExpressions;

namespace Marketplace.Application.Ai;

/// <summary>
/// Reads price limits from the shopper's own words with plain code: "under 20", "below ₹2k",
/// "between 500 and 1500", "over 300". Rules this clear are more reliable in code than in a
/// small LLM, which was seen turning "under 20" into minPrice 20 and copying 2000 from a prompt example.
/// </summary>
public static partial class PriceHints
{
    public sealed record Range(decimal? Min, decimal? Max);

    public static Range Parse(string text)
    {
        var between = Between().Match(text);
        if (between.Success && TryAmount(between.Groups["a"], out var a) && TryAmount(between.Groups["b"], out var b))
            return a <= b ? new Range(a, b) : new Range(b, a);

        decimal? max = null, min = null;
        var under = Under().Match(text);
        if (under.Success && TryAmount(under.Groups["n"], out var upper)) max = upper;
        var over = Over().Match(text);
        if (over.Success && TryAmount(over.Groups["n"], out var lower)) min = lower;
        return new Range(min, max);
    }

    /// <summary>Every amount written in the text, so a model's number can be checked against it.</summary>
    public static IReadOnlySet<decimal> AmountsIn(string text) =>
        AnyAmount().Matches(text).Select(match => TryAmount(match.Groups["n"], out var value) ? value : (decimal?)null)
            .Where(value => value is not null).Select(value => value!.Value).ToHashSet();

    private static bool TryAmount(Group group, out decimal value)
    {
        var raw = group.Value.Replace(",", string.Empty).Trim();
        var thousands = raw.EndsWith('k') || raw.EndsWith('K');
        if (thousands) raw = raw[..^1];
        var ok = decimal.TryParse(raw, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out value);
        if (ok && thousands) value *= 1000;
        return ok && value > 0;
    }

    private const string Currency = @"(?:₹|rs\.?|inr|\$|usd)?\s*";
    private const string Number = @"(?<n>\d[\d,]*(?:\.\d+)?(?:\s*[kK]\b)?)";

    [GeneratedRegex(@"\b(?:under|below|less than|cheaper than|up to|upto|within|max(?:imum)?|at most)\s+" + Currency + Number, RegexOptions.IgnoreCase)]
    private static partial Regex Under();

    [GeneratedRegex(@"\b(?:over|above|more than|at least|min(?:imum)?|starting at)\s+" + Currency + Number, RegexOptions.IgnoreCase)]
    private static partial Regex Over();

    [GeneratedRegex(@"\bbetween\s+" + Currency + @"(?<a>\d[\d,]*(?:\.\d+)?(?:\s*[kK]\b)?)\s+(?:and|to|-)\s+" + Currency + @"(?<b>\d[\d,]*(?:\.\d+)?(?:\s*[kK]\b)?)", RegexOptions.IgnoreCase)]
    private static partial Regex Between();

    [GeneratedRegex(Currency + Number, RegexOptions.IgnoreCase)]
    private static partial Regex AnyAmount();
}
