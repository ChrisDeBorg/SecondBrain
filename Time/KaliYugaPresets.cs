using Avalonia.Media;
using SecondBrain.Models;
using System.Collections.Generic;

namespace SecondBrain.Time;

public static class KaliYugaPresets
{
    public static List<TimelineEntry> CreateAllVariants()
    {
        var list = new List<TimelineEntry>();

        // 1. Klassisch: Surya Siddhanta / Aryabhata (432.000 Jahre)
        // Start: 18.02.3102 v. Chr. (astronomisch -3101.13), Ende: 428.899 n. Chr.
        // Sandhi (jeweils 36.000 Jahre am Anfang und Ende)
        double suryaStart = AstroTimeConverter.FromHistorical(-3102, 2, 18);
        double suryaEnd = 428899.0;
        list.Add(new TimelineEntry(
            Id: "ky-surya-siddhanta",
            Title: "Kali-Yuga (Surya Siddhanta / Aryabhata)",
            Category: "Kosmologie / Hinduismus",
            TimeSpan: new FuzzyTimeSpan(suryaStart, suryaStart, suryaEnd, suryaEnd, TimePrecision.Year, "18.02.3102 v. Chr. – 428.899 n. Chr. (432.000 J.)"),
            AccentColor: Color.Parse("#E05A47"),
            VariantGroup: "Kali-Yuga",
            Description: "Traditionelle puranische & astronomische Berechnung (1.200 Götterjahre × 360 = 432.000 Menschenjahre).",
            SubPhases: new List<TimelineSubPhase>
            {
                new("Sandhi-Eintritt (36.000 J.)", new FuzzyTimeSpan(suryaStart, suryaStart, suryaStart + 36000, suryaStart + 36000, TimePrecision.Year, ""), Color.Parse("#F29E4C")),
                new("Sandhi-Austritt (36.000 J.)", new FuzzyTimeSpan(suryaEnd - 36000, suryaEnd - 36000, suryaEnd, suryaEnd, TimePrecision.Year, ""), Color.Parse("#F29E4C"))
            }
        ));

        // 2. Sri Yukteswar ("The Holy Science", 1894): 2.400 Jahre Gesamtzyklus (1.200 absteigend + 1.200 aufsteigend)
        // Absteigend: 499 n. Chr. – 1699 n. Chr. | Aufsteigend: 1699 n. Chr. – 2899 n. Chr.
        list.Add(new TimelineEntry(
            Id: "ky-yukteswar",
            Title: "Kali-Yuga (Sri Yukteswar – 2.400 J.)",
            Category: "Kosmologie / Kryia-Tradition",
            TimeSpan: new FuzzyTimeSpan(499, 499, 2899, 2899, TimePrecision.Year, "499 – 2899 n. Chr. (2 × 1.200 J.)"),
            AccentColor: Color.Parse("#4EA8DE"),
            VariantGroup: "Kali-Yuga",
            Description: "Präzessions-basierter 24.000-Jahre-Zyklus: Absteigendes Kali-Yuga (499–1699) und aufsteigendes Kali-Yuga (1699–2899).",
            SubPhases: new List<TimelineSubPhase>
            {
                new("Absteigend + Sandhi (499–1699)", new FuzzyTimeSpan(499, 499, 1699, 1699, TimePrecision.Year, ""), Color.Parse("#3A86FF")),
                new("Aufsteigend + Sandhi (1699–2899)", new FuzzyTimeSpan(1699, 1699, 2899, 2899, TimePrecision.Year, ""), Color.Parse("#8338EC"))
            }
        ));

        // 3. René Guénon / Traditionalistische Schule (6.480 Jahre im 64.800-J.-Manvantara)
        // Ende im 20./21. Jh. -> Beginn ca. 4480 v. Chr.
        double guenonStart = AstroTimeConverter.FromHistorical(-4480, 1, 1);
        list.Add(new TimelineEntry(
            Id: "ky-guenon",
            Title: "Kali-Yuga (René Guénon / Traditionalismus)",
            Category: "Kosmologie / Metaphysik",
            TimeSpan: new FuzzyTimeSpan(guenonStart - 150, guenonStart, 1999, 2050, TimePrecision.Approximate, "ca. 4480 v. Chr. – ca. 2000 n. Chr. (6.480 J.)"),
            AccentColor: Color.Parse("#9B5DE5"),
            VariantGroup: "Kali-Yuga",
            Description: "1/10 eines 64.800-jährigen Manvantara (basierend auf dem Präzessions-Faktor 72 × 90)."
        ));

        // 4. Puranische / Saptarshi-Kurzvariante (1.200 Menschenjahre ab 3102 v. Chr. oder 1400 v. Chr.)
        double saptarshiStart = AstroTimeConverter.FromHistorical(-3102, 1, 1);
        double saptarshiEnd = AstroTimeConverter.FromHistorical(-1902, 1, 1);
        list.Add(new TimelineEntry(
            Id: "ky-1200-menschenjahre",
            Title: "Kali-Yuga (1.200 Menschenjahre – wörtlich)",
            Category: "Kosmologie / Textkritik",
            TimeSpan: new FuzzyTimeSpan(saptarshiStart, saptarshiStart, saptarshiEnd, saptarshiEnd, TimePrecision.Year, "3102 v. Chr. – 1902 v. Chr. (1.200 J.)"),
            AccentColor: Color.Parse("#00BBF9"),
            VariantGroup: "Kali-Yuga",
            Description: "Wörtliche Lesart der 1.200 Jahre im Mahabharata/Manusmriti ohne Multiplikation mit 360."
        ));

        // 5. Mahabharata-Krieg / Puranische Spätdatierung (ca. 1400 v. Chr. – 200 v. Chr. oder 1300 n. Chr.)
        double lateStart = AstroTimeConverter.FromHistorical(-1400, 1, 1);
        list.Add(new TimelineEntry(
            Id: "ky-puranic-late",
            Title: "Kali-Yuga (Historisch-Puranische Spätdatierung)",
            Category: "Kosmologie / Chronologie",
            TimeSpan: new FuzzyTimeSpan(lateStart - 100, lateStart, 1300, 1350, TimePrecision.Approximate, "ca. 1400 v. Chr. – ca. 1300 n. Chr. (2.700 J.)"),
            AccentColor: Color.Parse("#F15BB5"),
            VariantGroup: "Kali-Yuga",
            Description: "Saptarshi-Kalender-Rekonstruktion (27 Jahrhunderte ab dem historischen Bharata-Krieg)."
        ));

        return list;
    }
}