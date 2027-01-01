using System.Globalization;
using static Ylkm.Core.Sprache;

namespace Ylkm.Core.Modell;

/// <summary>Bringt Datumseingaben ins Anzeigeformat TT.MM.JJJJ, auch ohne Trennzeichen („110226“).</summary>
public static class Datumseingabe
{
    private static string Beispiel => T("zum Beispiel 11.02.2026 oder 110226");

    /// <summary>Was sich nicht eindeutig deuten lässt, bleibt unverändert.</summary>
    public static string Vereinheitlichen(string wert) =>
        Lesen(wert) is { } datum ? datum.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture) : wert;

    /// <returns>Hinweistext oder null, wenn das Datum eindeutig ist.</returns>
    public static string? Pruefen(string wert)
    {
        string w = wert.Trim();
        if (Lesen(w) is not null) return null;
        if (w.All(char.IsAsciiDigit))
        {
            if (w.Length is < 6 or 7)
                return F($"{w.Length} Ziffern lassen sich nicht eindeutig als Datum deuten. Bitte Tag und Monat zweistellig eingeben, {Beispiel}.");
            if (w.Length > 8) return F($"Das sind zu viele Ziffern für ein Datum. Bitte als TT.MM.JJJJ eingeben, {Beispiel}.");
            return T("Dieses Datum gibt es nicht. Bitte Tag und Monat prüfen.");
        }
        var teile = Teile(w);
        return teile.Length == 3 && teile.All(t => t.Length > 0 && t.All(char.IsAsciiDigit))
            ? T("Dieses Datum gibt es nicht oder es ist nicht eindeutig. Bitte als TT.MM.JJJJ eingeben.")
            : F($"Bitte das Datum als TT.MM.JJJJ eingeben, {Beispiel}.");
    }

    private static DateOnly? Lesen(string wert)
    {
        string w = wert.Trim();
        if (w.Length == 0) return null;
        if (w.All(char.IsAsciiDigit))
            return w.Length switch
            {
                6 => Datum(w[4..], w[2..4], w[..2]),
                // Üblich ist TTMMJJJJ. Nur wenn das kein Datum ergibt, JJJJMMTT versuchen.
                8 => Datum(w[4..], w[2..4], w[..2]) ?? Datum(w[..4], w[4..6], w[6..]),
                _ => null,
            };

        var t = Teile(w);
        if (t.Length != 3 || t.Any(x => x.Length == 0 || !x.All(char.IsAsciiDigit))) return null;
        return t[0].Length == 4 ? Datum(t[0], t[1], t[2]) : Datum(t[2], t[1], t[0]);
    }

    private static string[] Teile(string w) =>
        w.Split(['.', '-', '/', ',', ' '], StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

    private static DateOnly? Datum(string jahr, string monat, string tag)
    {
        if (jahr.Length is not (2 or 4) || monat.Length > 2 || tag.Length > 2) return null;
        int j = int.Parse(jahr, CultureInfo.InvariantCulture), m = int.Parse(monat, CultureInfo.InvariantCulture), t = int.Parse(tag, CultureInfo.InvariantCulture);
        if (jahr.Length == 2)
        {
            // Bis 30 Jahre voraus (Ablauf eines Ausweises), sonst Vergangenheit (Geburtstag)
            int heute = DateTime.Today.Year;
            j += heute / 100 * 100;
            if (j > heute + 30) j -= 100;
        }
        if (j < 1000 || m is < 1 or > 12 || t < 1 || t > DateTime.DaysInMonth(j, m)) return null;
        return new DateOnly(j, m, t);
    }
}
