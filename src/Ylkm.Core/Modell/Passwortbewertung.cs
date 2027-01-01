using System.Globalization;

namespace Ylkm.Core.Modell;

public enum Staerke { ZuKurz, Schwach, Mittel, Gut, SehrGut }

/// <summary>
/// Grobe Schätzung ohne Wörterbuch. Häufige Bausteine, Wiederholungen, Zahlenreihen und
/// Tastaturfolgen zählen kaum. Mehrere normale Wörter hintereinander werden eher überschätzt.
/// </summary>
public static class Passwortbewertung
{
    private static readonly string[] Bausteine =
    [
        "passwort", "password", "tresor", "geheim", "hallo", "willkommen", "welcome", "admin", "schatz",
        "sommer", "winter", "fruehling", "herbst", "login", "master", "letmein", "iloveyou", "dragon",
    ];

    private static readonly string[] Reihen =
        ["qwertzuiop", "qwertyuiop", "asdfghjkl", "yxcvbnm", "zxcvbnm", "abcdefghijklmnopqrstuvwxyz", "01234567890"];

    /// <summary>Ein Emoji ist ein Zeichen, auch wenn es technisch mehrere belegt.</summary>
    public static int SichtbareZeichen(ReadOnlySpan<char> text)
    {
        int zeichen = 0;
        for (var rest = text; rest.Length > 0; zeichen++) rest = rest[StringInfo.GetNextTextElementLength(rest)..];
        return zeichen;
    }

    public static Staerke Bewerten(string passwort)
    {
        if (SichtbareZeichen(passwort) < TresorSitzung.MindestlaengeMasterpasswort) return Staerke.ZuKurz;

        double bits = WirksameLaenge(passwort) * Math.Log2(Zeichenvorrat(passwort));
        return bits switch
        {
            < 50 => Staerke.Schwach,
            < 65 => Staerke.Mittel,
            < 95 => Staerke.Gut,
            _ => Staerke.SehrGut,
        };
    }

    private static double WirksameLaenge(string passwort)
    {
        string text = passwort.ToLowerInvariant()
            .Replace('4', 'a').Replace('@', 'a').Replace('0', 'o').Replace('3', 'e').Replace('$', 's');
        string original = passwort.ToLowerInvariant();

        double laenge = 0;
        for (int i = 0; i < text.Length;)
        {
            if (Bausteine.FirstOrDefault(b => string.CompareOrdinal(text, i, b, 0, b.Length) == 0) is { } baustein)
            {
                laenge += 1.5;
                i += baustein.Length;
                continue;
            }
            if (IstJahreszahl(original.AsSpan(i)))
            {
                laenge += 1;
                i += 4;
                continue;
            }
            laenge += i > 0 && IstFortsetzung(original[i - 1], original[i]) ? 0.25 : 1;
            i++;
        }
        return laenge;
    }

    private static bool IstJahreszahl(ReadOnlySpan<char> text) =>
        text is ['1', '9', >= '0' and <= '9', >= '0' and <= '9', ..] or ['2', '0', >= '0' and <= '9', >= '0' and <= '9', ..];

    private static bool IstFortsetzung(char vorher, char jetzt) =>
        vorher == jetzt || Reihen.Any(r =>
            r.Contains($"{vorher}{jetzt}", StringComparison.Ordinal) || r.Contains($"{jetzt}{vorher}", StringComparison.Ordinal));

    private static int Zeichenvorrat(string passwort)
    {
        int vorrat = 0;
        if (passwort.Any(char.IsAsciiLetterLower)) vorrat += 26;
        if (passwort.Any(char.IsAsciiLetterUpper)) vorrat += 26;
        if (passwort.Any(char.IsAsciiDigit)) vorrat += 10;
        if (passwort.Any(z => !char.IsAsciiLetterOrDigit(z))) vorrat += 30;
        return Math.Max(vorrat, 2);
    }
}
