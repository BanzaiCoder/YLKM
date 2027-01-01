using System.Security.Cryptography;
using static Ylkm.Core.Sprache;

namespace Ylkm.Core.Modell;

[Flags]
public enum Zeichengruppen
{
    Keine = 0,
    Kleinbuchstaben = 1,
    Grossbuchstaben = 2,
    Ziffern = 4,

    /// <summary>Gängige Sonderzeichen, die fast jeder Dienst annimmt.</summary>
    Sonderzeichen = 8,
    Alle = Kleinbuchstaben | Grossbuchstaben | Ziffern | Sonderzeichen,

    // Einzeln wählbar statt der gesammelten Sonderzeichen
    Satzzeichen = 16,
    Anfuehrungszeichen = 32,
    Striche = 64,
    Rechenzeichen = 128,
    Klammern = 256,
    Symbole = 512,
    Umlaute = 1024,
}

public sealed record Generatorvorgaben(int Laenge, Zeichengruppen Gruppen)
{
    /// <summary>Ohne 0/O, 1/l/I und Ähnliches.</summary>
    public bool OhneVerwechselbare { get; init; }

    /// <summary>Weitere Zeichen, aus denen gewählt wird.</summary>
    public string Zusaetzlich { get; init; } = "";

    public string Ausgeschlossen { get; init; } = "";

    /// <summary>Jede gewählte Gruppe kommt mindestens einmal vor.</summary>
    public bool AusJederGruppe { get; init; } = true;
}

public static class Passwortgenerator
{
    public const int MinLaenge = 4;
    public const int MaxLaenge = 128;

    private const string Verwechselbar = "0Oo1lI|";

    private static readonly (Zeichengruppen Gruppe, string Zeichen)[] Vorrat =
    [
        (Zeichengruppen.Kleinbuchstaben, "abcdefghijklmnopqrstuvwxyz"),
        (Zeichengruppen.Grossbuchstaben, "ABCDEFGHIJKLMNOPQRSTUVWXYZ"),
        (Zeichengruppen.Ziffern, "0123456789"),
        (Zeichengruppen.Sonderzeichen, "!#$%&()*+,-./:;<=>?@[]^_{|}~"),
        (Zeichengruppen.Satzzeichen, ".,:;!?"),
        (Zeichengruppen.Anfuehrungszeichen, "\"'"),
        (Zeichengruppen.Striche, "-_/\\|"),
        (Zeichengruppen.Rechenzeichen, "+*=<>"),
        (Zeichengruppen.Klammern, "()[]{}"),
        (Zeichengruppen.Symbole, "#$%&@^`~"),
        (Zeichengruppen.Umlaute, "äöüÄÖÜß§€"),
    ];

    /// <summary>Zeichen einer Gruppe, etwa zur Anzeige.</summary>
    public static string Zeichen(Zeichengruppen gruppe) => Vorrat.Single(v => v.Gruppe == gruppe).Zeichen;

    public static string Erzeugen(int laenge, Zeichengruppen gruppen, bool ohneVerwechselbare) =>
        Erzeugen(new Generatorvorgaben(laenge, gruppen) { OhneVerwechselbare = ohneVerwechselbare });

    /// <returns>Warum es mit diesen Vorgaben nicht geht, oder null.</returns>
    public static string? Pruefen(Generatorvorgaben v)
    {
        var auswahl = Auswahl(v);
        return auswahl.Count == 0 ? T("Bitte mindestens eine Zeichenart auswählen.")
            : v.AusJederGruppe && v.Laenge < auswahl.Count ? F($"Für ein Zeichen aus jeder Gruppe sind mindestens {auswahl.Count} Stellen nötig.")
            : null;
    }

    /// <summary>
    /// Kryptografisch sicherer Zufall. Soll jede Gruppe vorkommen, wird neu gezogen, bis das zutrifft.
    /// Dadurch bleiben alle zulässigen Passwörter gleich wahrscheinlich.
    /// </summary>
    public static string Erzeugen(Generatorvorgaben v)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(v.Laenge, MinLaenge);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(v.Laenge, MaxLaenge);
        if (Pruefen(v) is { } fehler) throw new TresorException(fehler);

        var auswahl = Auswahl(v);
        char[] alle = [.. auswahl.SelectMany(g => g).Distinct()];
        for (int i = 0; i < 1000; i++)
        {
            string passwort = RandomNumberGenerator.GetString(alle, v.Laenge);
            if (!v.AusJederGruppe || auswahl.All(gruppe => passwort.AsSpan().ContainsAny(gruppe))) return passwort;
        }

        // Kurz und viele kleine Gruppen: ein Zeichen aus jeder, den Rest frei, dann mischen
        char[] zeichen = [.. auswahl.Select(g => g[RandomNumberGenerator.GetInt32(g.Length)]),
            .. RandomNumberGenerator.GetString(alle, v.Laenge - auswahl.Count)];
        RandomNumberGenerator.Shuffle<char>(zeichen);
        return new string(zeichen);
    }

    public static double Bits(int laenge, Zeichengruppen gruppen, bool ohneVerwechselbare) =>
        Bits(new Generatorvorgaben(laenge, gruppen) { OhneVerwechselbare = ohneVerwechselbare });

    /// <summary>Stärke in Bit. Anders als bei selbst gewählten Passwörtern lässt sie sich aus der Zeichenzahl berechnen.</summary>
    public static double Bits(Generatorvorgaben v)
    {
        int anzahl = Auswahl(v).SelectMany(g => g).Distinct().Count();
        return anzahl == 0 ? 0 : v.Laenge * Math.Log2(anzahl);
    }

    private static List<string> Auswahl(Generatorvorgaben v) =>
        [.. Vorrat.Where(g => v.Gruppen.HasFlag(g.Gruppe)).Select(g => g.Zeichen).Append(v.Zusaetzlich)
            .Select(g => string.Concat(g.Where(z => !char.IsWhiteSpace(z) && !char.IsControl(z) && !char.IsSurrogate(z)
                && !v.Ausgeschlossen.Contains(z) && !(v.OhneVerwechselbare && Verwechselbar.Contains(z))).Distinct()))
            .Where(g => g.Length > 0)];
}
