using System;
using System.Globalization;
using System.Text.RegularExpressions;

namespace SecondBrain.Time;

public static partial class AstroTimeConverter
{
    /// <summary>
    /// Wandelt ein reguläres .NET DateTime (ab Jahr 1 n. Chr.) in ein kontinuierliches astronomisches Jahr um.
    /// Beispiel: 18.04.1975 12:02 -> 1975.29452...
    /// </summary>
    public static double FromDateTime(DateTime dt)
    {
        int year = dt.Year;
        int daysInYear = DateTime.IsLeapYear(year) ? 366 : 365;

        // Tagesbruchteil inkl. Stunden, Minuten, Sekunden (0-basiert)
        double dayOfYearFraction = (dt.DayOfYear - 1) + dt.TimeOfDay.TotalDays;

        return year + (dayOfYearFraction / daysInYear);
    }

    /// <summary>
    /// Wandelt ein astronomisches Jahr zurück in ein .NET DateTime (sofern >= 1 n. Chr.).
    /// </summary>
    public static DateTime? ToDateTime(double astroYear)
    {
        if (astroYear < 1.0 || astroYear >= 10000.0)
            return null; // Außerhalb des .NET DateTime-Bereichs

        int year = (int)Math.Floor(astroYear);
        double fraction = astroYear - year;
        int daysInYear = DateTime.IsLeapYear(year) ? 366 : 365;

        double totalDays = fraction * daysInYear;
        return new DateTime(year, 1, 1, 0, 0, 0, DateTimeKind.Unspecified)
            .AddDays(totalDays);
    }

    /// <summary>
    /// Erzeugt ein astronomisches Jahr aus historischen Angaben (inkl. v. Chr.).
    /// Hinweis: Historisch gibt es kein Jahr 0 -> 1 v. Chr. entspricht astronomisch Jahr 0.
    /// </summary>
    public static double FromHistorical(int historicalYear, int month = 1, int day = 1, int hour = 0, int minute = 0)
    {
        if (historicalYear == 0)
            throw new ArgumentOutOfRangeException(nameof(historicalYear), "Historisch gibt es kein Jahr 0 (nutze -1 für 1 v. Chr.).");

        // Umrechnung historisches Jahr -> astronomisches Jahr
        int astroYear = historicalYear < 0 ? historicalYear + 1 : historicalYear;

        bool isLeap = IsAstronomicalLeapYear(astroYear);
        int daysInYear = isLeap ? 366 : 365;

        int dayOfYear = GetDayOfYear(month, day, isLeap);
        double dayFraction = (dayOfYear - 1) + (hour / 24.0) + (minute / 1440.0);

        return astroYear + (dayFraction / daysInYear);
    }

    /// <summary>
    /// Formatiert ein astronomisches Jahr wieder sauber für die Anzeige auf der Timeline.
    /// </summary>
    public static string Format(double astroYear, bool includeMonth = false)
    {
        int yearInt = (int)Math.Floor(astroYear);
        double fraction = astroYear - yearInt;

        // Zurück ins historische Jahr (ohne Jahr 0)
        string yearLabel = yearInt <= 0
            ? $"{Math.Abs(yearInt - 1)} v. Chr."
            : $"{yearInt}";

        if (!includeMonth)
            return yearLabel;

        int month = Math.Clamp((int)Math.Floor(fraction * 12.0) + 1, 1, 12);
        string monthName = CultureInfo.CurrentCulture.DateTimeFormat.GetAbbreviatedMonthName(month);
        return $"{monthName} {yearLabel}";
    }

    /// <summary>
    /// Einfacher Parser für natürliche Eingaben wie "18.04.1975", "3102 v. Chr.", "-3102", "2026.5"
    /// </summary>
    public static double ParseSimple(string input)
    {
        input = input.Trim();

        // 1. Standard-Datum (z. B. "18.04.1975" oder "18.04.1975 12:02")
        if (DateTime.TryParse(input, CultureInfo.GetCultureInfo("de-AT"), DateTimeStyles.None, out var dt))
            return FromDateTime(dt);

        // 2. "v. Chr." / "BC" erkennen (z. B. "3102 v. Chr." oder "18.02.3102 v. Chr.")
        var bcMatch = BcRegex().Match(input);
        if (bcMatch.Success)
        {
            int year = int.Parse(bcMatch.Groups["year"].Value);
            int month = bcMatch.Groups["month"].Success ? int.Parse(bcMatch.Groups["month"].Value) : 1;
            int day = bcMatch.Groups["day"].Success ? int.Parse(bcMatch.Groups["day"].Value) : 1;
            return FromHistorical(-year, month, day);
        }

        // 3. Reines Jahr oder Dezimaljahr (z. B. "2028" oder "-3101.87")
        if (double.TryParse(input, NumberStyles.Float, CultureInfo.InvariantCulture, out double raw))
            return raw;

        throw new FormatException($"Zeitangabe '{input}' konnte nicht interpretiert werden.");
    }

    private static bool IsAstronomicalLeapYear(int astroYear) =>
        (astroYear % 4 == 0 && astroYear % 100 != 0) || (astroYear % 400 == 0);

    private static int GetDayOfYear(int month, int day, bool isLeap)
    {
        ReadOnlySpan<int> daysBeforeMonth = new int[] { 0, 31, 59, 90, 120, 151, 181, 212, 243, 273, 304, 334 }; 
        int doy = daysBeforeMonth[Math.Clamp(month, 1, 12) - 1] + day;
        if (isLeap && month > 2) doy++;
        return doy;
    }

    [GeneratedRegex(@"^(?:(?<day>\d{1,2})\.(?<month>\d{1,2})\.)?(?<year>\d+)\s*(?:v\.\s*Chr\.|vChr|BC)$", RegexOptions.IgnoreCase)]
    private static partial Regex BcRegex();
}

