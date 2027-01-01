using static Ylkm.Core.Sprache;

namespace Ylkm.Core.Modell;

/// <summary>
/// Kartennummern nach ISO/IEC 7812: Branche (erste Ziffer), Herausgeber (erste 6 bis 8 Ziffern), Kontonummer, Prüfziffer.
/// Die Hinweise nennen nie Ziffern oder Herausgeber, denn das Feld ist beim Bearbeiten meist verdeckt.
/// </summary>
public static class Kartennummer
{
    /// <summary>Kartennetze, deren Stellenzahl feststeht. Alle übrigen Nummern werden nur allgemein geprüft.</summary>
    private static readonly (int Von, int Bis, int[] Stellen)[] Netze =
    [
        (400000, 499999, [13, 16, 19]), // Visa
        (510000, 559999, [16]),         // Mastercard
        (222100, 272099, [16]),
        (340000, 349999, [15]),         // American Express
        (370000, 379999, [15]),
        (300000, 305999, [14, 16, 17, 18, 19]), // Diners Club
        (360000, 369999, [14, 15, 16, 17, 18, 19]),
        (380000, 399999, [14, 16, 17, 18, 19]),
        (352800, 358999, [16, 17, 18, 19]), // JCB
    ];

    /// <summary>
    /// „4111111111111111“ wird zu „4111 1111 1111 1111“, 15-stellige Nummern mit 34 oder 37 zu 4-6-5, 14-stellige zu 4-6-4.
    /// Was keine 13 bis 19 Ziffern hat, bleibt unverändert.
    /// </summary>
    public static string Vereinheitlichen(string wert)
    {
        string nummer = Kompakt(wert);
        if (nummer.Length is < 13 or > 19 || !nummer.All(char.IsAsciiDigit)) return wert;
        if (nummer.Length == 14 || nummer.Length == 15 && nummer[..2] is "34" or "37")
            return $"{nummer[..4]} {nummer[4..10]} {nummer[10..]}";
        return string.Join(' ', nummer.Chunk(4).Select(b => new string(b)));
    }

    /// <summary>Nur die Ziffern, wie Bestellformulare sie erwarten. Anderes unverändert.</summary>
    public static string OhneAbstaende(string wert) =>
        Kompakt(wert) is { Length: >= 13 and <= 19 } nummer && nummer.All(char.IsAsciiDigit) ? nummer : wert;

    /// <returns>Hinweistext oder null, wenn alles stimmig ist.</returns>
    public static string? Pruefen(string wert)
    {
        string nummer = Kompakt(wert);
        if (!nummer.All(char.IsAsciiDigit)) return T("Eine Kartennummer besteht nur aus Ziffern.");
        if (nummer.Length is < 13 or > 19) return F($"Eine Kartennummer hat 13 bis 19 Stellen, eingegeben sind {nummer.Length}.");

        int herausgeber = int.Parse(nummer.AsSpan(0, 6));
        if (Netze.FirstOrDefault(n => herausgeber >= n.Von && herausgeber <= n.Bis).Stellen is { } stellen && !stellen.Contains(nummer.Length))
            return F($"Kartennummern mit diesem Anfang haben {Aufzaehlung(stellen)} Stellen, eingegeben sind {nummer.Length}.");
        if (!PruefzifferStimmt(nummer)) return T("Die Prüfziffer passt nicht. Vermutlich ist eine Stelle vertippt.");
        return nummer[0] is >= '2' and <= '6' ? null
            : T("Die Prüfziffer stimmt, aber die erste Ziffer ist für Zahlungskarten ungewöhnlich. Sie beginnen mit 2 bis 6.");
    }

    private static string Aufzaehlung(int[] stellen) => stellen.Length == 1 ? stellen[0].ToString()
        : string.Join(", ", stellen[..^1]) + T(" oder ") + stellen[^1];

    private static string Kompakt(string wert) => string.Concat(wert.Where(z => !char.IsWhiteSpace(z) && z is not ('-' or '.')));

    /// <summary>Luhn-Verfahren: von rechts jede zweite Ziffer verdoppeln.</summary>
    private static bool PruefzifferStimmt(string nummer)
    {
        int summe = 0;
        for (int i = 0; i < nummer.Length; i++)
        {
            int ziffer = nummer[^(i + 1)] - '0';
            if (i % 2 == 1 && (ziffer *= 2) > 9) ziffer -= 9;
            summe += ziffer;
        }
        return summe % 10 == 0;
    }
}
