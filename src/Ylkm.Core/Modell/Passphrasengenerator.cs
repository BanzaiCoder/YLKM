using System.Security.Cryptography;

namespace Ylkm.Core.Modell;

public enum Schreibweise { Klein, GrosserAnfang, Gross }

public enum Wortschatz
{
    Deutsch,
    Englisch,

    /// <summary>Deutsche und englische Wörter gemischt, beide Sprachen kommen vor.</summary>
    SprachMix,

    /// <summary>Kleine, meist unsinnige deutsche Sätze: „mutige Tiger malen blaue Lampen heimlich“.</summary>
    Aussprechbar,
}

/// <summary>Reiht zufällige Wörter aneinander: leicht zu merken und durch die Anzahl der Wörter trotzdem sicher.</summary>
public static class Passphrasengenerator
{
    public const int MinWoerter = 3;
    public const int MaxWoerter = 12;

    private static readonly Lazy<string[]> Deutsch = new(() => Lesen("woerter-de.txt").Split('\n', StringSplitOptions.RemoveEmptyEntries));
    private static readonly Lazy<string[]> Englisch = new(() => Lesen("woerter-en.txt").Split('\n', StringSplitOptions.RemoveEmptyEntries));
    private static readonly Lazy<string[]> Beide = new(() => [.. Deutsch.Value.Union(Englisch.Value)]);
    private static readonly Lazy<HashSet<string>> NurDeutsch = new(() => [.. Deutsch.Value.Except(Englisch.Value)]);
    private static readonly Lazy<HashSet<string>> NurEnglisch = new(() => [.. Englisch.Value.Except(Deutsch.Value)]);

    /// <summary>Eine Zeile je Wortart. In der Mehrzahl passen Eigenschaft, Hauptwort und Tätigkeit immer zusammen.</summary>
    private static readonly Lazy<string[][]> Satzteile = new(() =>
        [.. Lesen("saetze-de.txt").Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(z => z.Split(' '))]);

    /// <summary>Wörter ohne Umlaute, damit sie auf jeder Tastatur funktionieren.</summary>
    public static IReadOnlyList<string> Woerter(Wortschatz schatz) => schatz switch
    {
        Wortschatz.Englisch => Englisch.Value,
        Wortschatz.SprachMix => Beide.Value,
        Wortschatz.Aussprechbar => [.. Satzteile.Value.SelectMany(t => t).Distinct()],
        _ => Deutsch.Value,
    };

    /// <param name="mitZahl">Hängt an ein zufälliges Wort eine Ziffer an, für Dienste, die eine Zahl verlangen.</param>
    public static string Erzeugen(Wortschatz schatz, int woerter, string trenner, Schreibweise schreibweise, bool mitZahl)
    {
        AnzahlPruefen(woerter);
        string[] teile;
        if (schatz == Wortschatz.Aussprechbar)
            teile = [.. Satzbau(woerter).Select(art => Satzteile.Value[art][RandomNumberGenerator.GetInt32(Satzteile.Value[art].Length)])];
        else
        {
            var liste = schatz switch { Wortschatz.Englisch => Englisch.Value, Wortschatz.SprachMix => Beide.Value, _ => Deutsch.Value };
            do teile = RandomNumberGenerator.GetItems<string>(liste, woerter);
            while (schatz == Wortschatz.SprachMix && !(teile.Any(NurDeutsch.Value.Contains) && teile.Any(NurEnglisch.Value.Contains)));
        }

        for (int i = 0; i < teile.Length; i++)
            teile[i] = schreibweise switch
            {
                Schreibweise.Gross => teile[i].ToUpperInvariant(),
                Schreibweise.GrosserAnfang => char.ToUpperInvariant(teile[i][0]) + teile[i][1..],
                _ => teile[i],
            };
        if (mitZahl) teile[RandomNumberGenerator.GetInt32(woerter)] += RandomNumberGenerator.GetInt32(10);
        return string.Join(trenner, teile);
    }

    /// <summary>Stärke in Bit. Angenommen wird, dass ein Angreifer Wortliste und Satzbau kennt.</summary>
    public static double Bits(Wortschatz schatz, int woerter, bool mitZahl)
    {
        AnzahlPruefen(woerter);
        double bits = schatz switch
        {
            Wortschatz.Aussprechbar => Satzbau(woerter).Sum(art => Math.Log2(Satzteile.Value[art].Length)),
            // Ohne die Mischungen, die nur aus einer Sprache bestehen. Bei drei Wörtern fehlt dadurch höchstens ein Viertel.
            Wortschatz.SprachMix => woerter * Math.Log2(Beide.Value.Length) + Math.Log2(1 - Math.Pow(0.5, woerter - 1)),
            _ => woerter * Math.Log2(Woerter(schatz).Count),
        };
        return bits + (mitZahl ? Math.Log2(10 * woerter) : 0);
    }

    /// <summary>Wortarten als Zeile der Satzteile: 0 Eigenschaft, 1 Hauptwort, 2 Tätigkeit, 3 Umstand.</summary>
    private static int[] Satzbau(int woerter) => woerter switch
    {
        3 => [0, 1, 2],
        4 => [1, 2, 0, 1],
        5 => [0, 1, 2, 0, 1],
        6 => [0, 1, 2, 0, 1, 3],
        _ => [.. Satzbau(woerter - woerter / 2), .. Satzbau(woerter / 2)],
    };

    private static void AnzahlPruefen(int woerter)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(woerter, MinWoerter);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(woerter, MaxWoerter);
    }

    private static string Lesen(string name)
    {
        using var quelle = new StreamReader(typeof(Passphrasengenerator).Assembly.GetManifestResourceStream(name)!);
        return quelle.ReadToEnd().Replace("\r", "");
    }
}
