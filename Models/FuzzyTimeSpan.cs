using SecondBrain.Time;
using System;
using System.Globalization;
using System.Text.RegularExpressions;

namespace SecondBrain.Models;

public readonly partial record struct FuzzyTimeSpan(
    double EarliestStart,
    double CoreStart,
    double CoreEnd,
    double LatestEnd,
    TimePrecision Precision,
    string DisplayText
)
{
    public bool IsPoint => Math.Abs(LatestEnd - EarliestStart) < 1e-6;
    public double MidPoint => (CoreStart + CoreEnd) * 0.5;

    [GeneratedRegex(@"^(?<start>.+?)\s*(?:\.\.|\s+[-–—]\s+|\s+bis\s+)\s*(?<end>.+)$", RegexOptions.IgnoreCase)]
    private static partial Regex RangeRegex();

    [GeneratedRegex(@"^(?<sign>-)?(?<year>\d{1,3}(?:\.\d{3})+|\d{1,7})\s*(?:(?<bc>v\.?\s*Chr\.?|vChr|BC)|(?:n\.?\s*Chr\.?|nChr|AD))?$", RegexOptions.IgnoreCase)]
    private static partial Regex YearOnlyRegex();


}


public static partial class FuzzyTimeParser
{
    private static readonly CultureInfo DeAt = CultureInfo.GetCultureInfo("de-AT");

    public static FuzzyTimeSpan Parse(string input)
    {
        if (string.IsNullOrWhiteSpace(input))
            throw new ArgumentException("Zeitangabe darf nicht leer sein.", nameof(input));

        string original = input.Trim();
        string text = original;

        // 1. Prüfen auf Unschärfe-Präfix ("ca.", "um", "~", "etwa")
        bool isApprox = ApproxPrefixRegex().IsMatch(text);
        if (isApprox)
            text = ApproxPrefixRegex().Replace(text, "").Trim();

        // 2. Zeitraum mit "..", "-", "–", "—" oder "bis"
        var rangeMatch = RangeRegex().Match(text);
        if (rangeMatch.Success)
        {
            var left = Parse(rangeMatch.Groups["start"].Value.Trim());
            var right = Parse(rangeMatch.Groups["end"].Value.Trim());

            double pad = isApprox ? Math.Max(0.5, (right.CoreEnd - left.CoreStart) * 0.15) : 0.0;
            return new FuzzyTimeSpan(
                left.EarliestStart - pad,
                left.CoreStart,
                right.CoreEnd,
                right.LatestEnd + pad,
                isApprox ? TimePrecision.Approximate : TimePrecision.Range,
                original
            );
        }

        // 3. Jahrhundert (z. B. "15. Jahrhundert", "15. Jh.", "3. Jh. v. Chr.")
        var centuryMatch = CenturyRegex().Match(text);
        if (centuryMatch.Success)
        {
            int century = int.Parse(centuryMatch.Groups["num"].Value);
            bool isBc = centuryMatch.Groups["bc"].Success;

            // 15. Jh. n. Chr. = 1401..1500 (astronomisch 1401.0 bis 1501.0)
            // 3. Jh. v. Chr.  = 300 v. Chr. bis 201 v. Chr. (astronomisch -299.0 bis -199.0)
            double start = isBc ? -(century * 100) + 1 : (century - 1) * 100 + 1;
            double end = start + 100.0;
            double fade = isApprox ? 25.0 : 10.0;

            return new FuzzyTimeSpan(start - fade, start, end, end + fade, TimePrecision.Century, original);
        }

        // 4. Jahrzehnt (z. B. "2020er", "1970er Jahre")
        var decadeMatch = DecadeRegex().Match(text);
        if (decadeMatch.Success)
        {
            int decadeStart = int.Parse(decadeMatch.Groups["num"].Value);
            bool isBc = decadeMatch.Groups["bc"].Success;
            double start = isBc ? -decadeStart + 1 : decadeStart;
            double end = start + 10.0;
            double fade = isApprox ? 3.0 : 1.0;

            return new FuzzyTimeSpan(start - fade, start, end, end + fade, TimePrecision.Decade, original);
        }

        // 5. Jahreszeiten (z. B. "Herbst 2026", "Frühjahr 1975")
        var seasonMatch = SeasonRegex().Match(text);
        if (seasonMatch.Success)
        {
            string season = seasonMatch.Groups["season"].Value.ToLowerInvariant();
            int year = int.Parse(seasonMatch.Groups["year"].Value);
            bool isBc = seasonMatch.Groups["bc"].Success;
            double astroYear = isBc ? -year + 1 : year;

            (double coreStartOffset, double coreEndOffset) = season switch
            {
                "frühling" or "frühjahr" => (0.22, 0.47), // ca. 20. März – 21. Juni
                "sommer" => (0.47, 0.72), // ca. 21. Juni – 22. Sept.
                "herbst" => (0.72, 0.97), // ca. 22. Sept. – 21. Dez.
                "winter" => (-0.03, 0.22), // ca. 21. Dez. Vorjahr – 20. März
                _ => (0.0, 1.0)
            };

            double s = astroYear + coreStartOffset;
            double e = astroYear + coreEndOffset;
            double fade = 0.06; // ca. 3 Wochen weicher Übergang

            return new FuzzyTimeSpan(s - fade, s, e, e + fade, TimePrecision.Season, original);
        }

        // 6. Monat + Jahr (z. B. "Oktober 2028", "Okt. 2027", "04.1975")
        if (TryParseMonthYear(text, out double monthStart, out double monthEnd))
        {
            double fade = isApprox ? (monthEnd - monthStart) * 0.5 : 0.0;
            return new FuzzyTimeSpan(
                monthStart - fade,
                monthStart,
                monthEnd,
                monthEnd + fade,
                isApprox ? TimePrecision.Approximate : TimePrecision.Month,
                original
            );
        }

        // 7. Reines Jahr (z. B. "3102 v. Chr.", "428.899 n. Chr.", "-3101", "1975")
        var yearOnlyMatch = YearOnlyRegex().Match(text);
        if (yearOnlyMatch.Success)
        {
            string cleanYear = yearOnlyMatch.Groups["year"].Value.Replace(".", "");
            int y = int.Parse(cleanYear);
            bool isNegative = yearOnlyMatch.Groups["sign"].Success;
            bool isBc = yearOnlyMatch.Groups["bc"].Success;

            double start = isNegative
                ? AstroTimeConverter.FromHistorical(y == 0 ? -1 : -y - 1, 1, 1)
                : AstroTimeConverter.FromHistorical(isBc ? -y : y, 1, 1);

            double end = start + 1.0;

            if (isApprox)
            {
                double fade = y >= 1000 ? 25.0 : 3.0;
                double mid = start + 0.5;
                return new FuzzyTimeSpan(mid - fade, mid - fade * 0.2, mid + fade * 0.2, mid + fade, TimePrecision.Approximate, original);
            }

            return new FuzzyTimeSpan(start, start, end, end, TimePrecision.Year, original);
        }


        // 8. Exaktes Datum (mit oder ohne Uhrzeit, inkl. v. Chr.)
        double exact = AstroTimeConverter.ParseSimple(text);
        bool hasTime = text.Contains(':');

        if (hasTime)
        {
            return new FuzzyTimeSpan(exact, exact, exact, exact, TimePrecision.Exact, original);
        }
        else
        {
            // Ganzer Tag (00:00 bis 24:00)
            double oneDay = 1.0 / 365.25;
            double fade = isApprox ? oneDay * 3.0 : 0.0;
            return new FuzzyTimeSpan(
                exact - fade,
                exact,
                exact + oneDay,
                exact + oneDay + fade,
                isApprox ? TimePrecision.Approximate : TimePrecision.Day,
                original
            );
        }
    }

    private static bool TryParseMonthYear(string text, out double start, out double end)
    {
        start = end = 0;

        // Formate wie "Oktober 2028", "Okt. 2028", "04/1975", "04.1975"
        string[] formats = ["MMMM yyyy", "MMM yyyy", "MM.yyyy", "MM/yyyy"];
        if (DateTime.TryParseExact(text, formats, DeAt, DateTimeStyles.None, out var dt))
        {
            start = AstroTimeConverter.FromDateTime(new DateTime(dt.Year, dt.Month, 1));
            int daysInMonth = DateTime.DaysInMonth(dt.Year, dt.Month);
            end = start + (daysInMonth / (DateTime.IsLeapYear(dt.Year) ? 366.0 : 365.0));
            return true;
        }
        return false;
    }

    [GeneratedRegex(@"^(?:ca\.?|circa|um|etwa|~)\s*", RegexOptions.IgnoreCase)]
    private static partial Regex ApproxPrefixRegex();

    [GeneratedRegex(@"^(?<start>.+?)\s*(?:\.\.|\s-\s|\sbis\s)\s*(?<end>.+)$", RegexOptions.IgnoreCase)]
    private static partial Regex RangeRegex();

    [GeneratedRegex(@"^(?<num>\d{1,2})\.\s*(?:Jahrhundert|Jh\.?)(?:\s*(?<bc>v\.\s*Chr\.|vChr|BC))?$", RegexOptions.IgnoreCase)]
    private static partial Regex CenturyRegex();

    [GeneratedRegex(@"^(?<num>\d{2,4})er(?:\s*Jahre)?(?:\s*(?<bc>v\.\s*Chr\.|vChr|BC))?$", RegexOptions.IgnoreCase)]
    private static partial Regex DecadeRegex();

    [GeneratedRegex(@"^(?<season>Frühling|Frühjahr|Sommer|Herbst|Winter)\s+(?<year>\d{1,4})(?:\s*(?<bc>v\.\s*Chr\.|vChr|BC))?$", RegexOptions.IgnoreCase)]
    private static partial Regex SeasonRegex();

    [GeneratedRegex(@"^(?<year>\d{1,4})(?:\s*(?<bc>v\.\s*Chr\.|vChr|BC))?$", RegexOptions.IgnoreCase)]
    private static partial Regex YearOnlyRegex();
}