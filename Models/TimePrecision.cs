namespace SecondBrain.Models;

public enum TimePrecision
{
    Exact,      // z. B. 18.04.1975 12:02
    Day,        // z. B. 02.12.2026
    Month,      // z. B. Dezember 2026
    Season,     // z. B. Herbst 2026
    Year,       // z. B. 2028
    Decade,     // z. B. 2020er
    Century,    // z. B. 15. Jahrhundert
    Approximate, // z. B. "ca. 3102 v. Chr."
    Range,      // z. B. "3102 v. Chr. - 3100 v. Chr."
}
