using System.Globalization;
using static Ylkm.Core.Sprache;

namespace Ylkm.Core.Modell;

/// <param name="Pfad">Übergeordnete Verzeichnisse, leer auf der obersten Ebene.</param>
/// <param name="Fundstelle">Feld, in dem der Treffer liegt, oder null, wenn der Name passt.</param>
public sealed record Suchtreffer(Guid Id, string Name, bool IstVerzeichnis, string Pfad, string? Fundstelle)
{
    public string? Fundstellentext => Fundstelle is null ? null : F($"Gefunden in: {Fundstelle}");
}

/// <summary>
/// Sucht in Namen und nicht sensiblen Inhalten. Feldbezeichnungen zählen nicht: „IBAN“ fände sonst jede Bankverbindung. Sensible Inhalte bleiben außen vor,
/// sonst ließe sich ein verdeckter Wert durch Ausprobieren in der Suche herausfinden.
/// </summary>
public static class Tresorsuche
{
    public const string Trenner = " › ";

    private static readonly CompareInfo Vergleich = CultureInfo.GetCultureInfo("de-DE").CompareInfo;

    /// <summary>Alle Wörter müssen vorkommen, egal in welchem Feld. Treffer im Namen stehen vorn.</summary>
    public static IReadOnlyList<Suchtreffer> Suchen(TresorDokument dokument, string text)
    {
        string[] woerter = text.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (woerter.Length == 0) return [];

        var treffer = new List<Suchtreffer>();
        Durchsuchen(dokument.Wurzel, "");
        return [.. treffer.OrderBy(t => t.Fundstelle is not null)];

        void Durchsuchen(Verzeichnis verzeichnis, string pfad)
        {
            foreach (var unter in verzeichnis.Unterverzeichnisse)
            {
                if (woerter.All(w => Enthaelt(unter.Name, w))) treffer.Add(new Suchtreffer(unter.Id, unter.Name, true, pfad, null));
                Durchsuchen(unter, pfad.Length == 0 ? unter.Name : pfad + Trenner + unter.Name);
            }
            foreach (var schublade in verzeichnis.Schubladen)
                if (Pruefen(schublade, pfad) is { } fund) treffer.Add(fund);
        }

        Suchtreffer? Pruefen(Tresorschublade schublade, string pfad)
        {
            string? fundstelle = null;
            foreach (string wort in woerter)
            {
                if (Enthaelt(schublade.Name, wort)) continue;
                var feld = schublade.Felder.FirstOrDefault(f => !f.Sensibel && Enthaelt(f.Wert, wort));
                if (feld is null && !Enthaelt(schublade.Notizen, wort)) return null;
                fundstelle ??= feld?.Bezeichnung ?? T("Notizen");
            }
            return new Suchtreffer(schublade.Id, schublade.Name, false, pfad, fundstelle);
        }
    }

    // Ohne Unterscheidung von Groß- und Kleinschreibung und Akzenten: "cafe" findet "Café"
    private static bool Enthaelt(string text, string wort) =>
        Vergleich.IndexOf(text, wort, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0;
}
