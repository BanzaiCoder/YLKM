using static Ylkm.Core.Sprache;

namespace Ylkm.Core.Modell;

public enum Zielart { Vorlagenfeld, Notizen, EigenesFeld }

/// <param name="Feld">Nur bei <see cref="Zielart.Vorlagenfeld"/>.</param>
public sealed record Feldziel(Zielart Art, VorlagenFeld? Feld = null);

public enum Uebereinstimmung
{
    /// <summary>Gleiche Bezeichnung.</summary>
    Genau,

    /// <summary>Andere Bezeichnung, aber vermutlich dasselbe gemeint. Sollte geprüft werden.</summary>
    Vermutet,

    /// <summary>Kein passendes Feld in der neuen Vorlage.</summary>
    Keine,
}

/// <param name="AusNotizen">Text in den Notizen, aus dem der Inhalt stammt, sonst null.</param>
public sealed record Feldzuordnung(Feld Bisher, Feldziel Ziel, Uebereinstimmung Uebereinstimmung, string? AusNotizen = null);

public sealed record Wechselergebnis(List<Feld> Felder, string Notizen, IReadOnlyList<Notizherkunft> Herkunft)
{
    public void Deconstruct(out List<Feld> felder, out string notizen) => (felder, notizen) = (Felder, Notizen);
}

/// <summary>Ganze Zeilen innerhalb der Notizen.</summary>
internal static class Notizblock
{
    public static int Finden(string notizen, string text)
    {
        if (text.Length == 0) return -1;
        for (int i = notizen.IndexOf(text, StringComparison.Ordinal); i >= 0; i = notizen.IndexOf(text, i + 1, StringComparison.Ordinal))
        {
            int ende = i + text.Length;
            if ((i == 0 || notizen[i - 1] == '\n') && (ende == notizen.Length || notizen[ende] is '\r' or '\n')) return i;
        }
        return -1;
    }

    public static string Entfernen(string notizen, string text)
    {
        int i = Finden(notizen, text);
        if (i < 0) return notizen;
        string davor = notizen[..i], danach = notizen[(i + text.Length)..];
        danach = danach.StartsWith("\r\n", StringComparison.Ordinal) ? danach[2..] : danach.StartsWith('\n') ? danach[1..] : danach;
        return danach.Length == 0 ? davor.TrimEnd() : davor + danach;
    }
}

/// <summary>Stellt eine Tresorschublade auf eine andere Vorlage um, ohne dass Inhalte verloren gehen.</summary>
public static class Vorlagenwechsel
{
    private static readonly string[][] Gleichbedeutend =
    [
        ["passwort", "kennwort", "password", "schlüssel", "wlan-schlüssel"],
        ["benutzername", "benutzer", "nutzername", "nutzer", "username", "user", "login", "loginname", "anmeldename", "account"],
        ["e-mail", "email", "mail", "e-mail-adresse", "mailadresse"],
        ["webadresse", "webseite", "website", "internetadresse", "url", "link", "homepage", "domain", "adresse (web)"],
        ["telefon", "telefonnummer", "rufnummer", "handy", "mobil", "handynummer"],
        ["kontoinhaber", "karteninhaber", "inhaber"],
        ["kundennummer", "kunden-nr.", "kundennr", "kunden-nr"],
    ];

    /// <summary>
    /// Schlägt für jedes ausgefüllte Feld ein Ziel vor. Ohne passendes Feld kommt der Inhalt in die Notizen;
    /// Sensibles bleibt stattdessen ein eigenes, verdecktes Feld, denn Notizen sind offen lesbar.
    /// </summary>
    public static IReadOnlyList<Feldzuordnung> Vorschlagen(IEnumerable<Feld> felder, Vorlage neu,
        string notizen = "", IReadOnlyList<Notizherkunft>? herkunft = null)
    {
        var offen = felder.Where(f => !string.IsNullOrWhiteSpace(f.Wert)).ToList();
        var ergebnis = new Dictionary<Feld, Feldzuordnung>();
        var frei = neu.Felder.ToList();
        var reihenfolge = offen.ToList();

        // Vom sichersten zum unsichersten Merkmal, damit genaue Treffer Vorrang haben
        Runde(Uebereinstimmung.Genau, (f, v) => Gleich(f.Bezeichnung, v.Bezeichnung));
        Runde(Uebereinstimmung.Vermutet, (f, v) => Gleichbedeutend.Any(g => Enthalten(g, f.Bezeichnung) && Enthalten(g, v.Bezeichnung)));
        Runde(Uebereinstimmung.Vermutet, (f, v) => f.Typ == v.Typ && f.Typ is not (Feldtyp.Text or Feldtyp.TextMehrzeilig or Feldtyp.Zahl or Feldtyp.Datum));
        Runde(Uebereinstimmung.Vermutet, (f, v) => TeilVon(f.Bezeichnung, v.Bezeichnung) || TeilVon(v.Bezeichnung, f.Bezeichnung));

        foreach (var feld in offen)
            ergebnis[feld] = new Feldzuordnung(feld, new Feldziel(feld.Sensibel ? Zielart.EigenesFeld : Zielart.Notizen), Uebereinstimmung.Keine);
        return [.. reihenfolge.Select(f => ergebnis[f]), .. AusNotizen(notizen, herkunft ?? [], frei)];

        void Runde(Uebereinstimmung art, Func<Feld, VorlagenFeld, bool> passt)
        {
            foreach (var feld in offen.ToList())
            {
                if (frei.FirstOrDefault(v => passt(feld, v)) is not { } ziel) continue;
                ergebnis[feld] = new Feldzuordnung(feld, new Feldziel(Zielart.Vorlagenfeld, ziel), art);
                frei.Remove(ziel);
                offen.Remove(feld);
            }
        }
    }

    /// <summary>
    /// Was ein früherer Wechsel in die Notizen gelegt hat, kehrt in sein Feld zurück, sobald es wieder eines gibt.
    /// Zeilen ohne gemerkte Herkunft zählen nur bei gleicher Bezeichnung und sollten geprüft werden. Eigener Text bleibt stehen.
    /// </summary>
    private static List<Feldzuordnung> AusNotizen(string notizen, IReadOnlyList<Notizherkunft> herkunft, List<VorlagenFeld> frei)
    {
        var ergebnis = new List<Feldzuordnung>();
        string rest = notizen;
        foreach (var h in herkunft)
        {
            if (Notizblock.Finden(rest, h.Text) < 0) continue;
            if ((frei.FirstOrDefault(v => Gleich(v.Bezeichnung, h.Bezeichnung))
                 ?? frei.FirstOrDefault(v => Gleichbedeutend.Any(g => Enthalten(g, h.Bezeichnung) && Enthalten(g, v.Bezeichnung)))) is { } ziel)
                Hinzu(ziel, h.Bezeichnung, h.Typ, h.Text, Uebereinstimmung.Genau);
            else rest = Notizblock.Entfernen(rest, h.Text); // nicht noch einmal als freie Zeile deuten
        }
        foreach (string zeile in rest.Split('\n').Select(z => z.TrimEnd('\r')).ToList())
        {
            int trenner = zeile.IndexOf(": ", StringComparison.Ordinal);
            if (trenner <= 0 || string.IsNullOrWhiteSpace(zeile[(trenner + 2)..])) continue;
            if (frei.FirstOrDefault(v => Gleich(v.Bezeichnung, zeile[..trenner])) is { } ziel)
                Hinzu(ziel, zeile[..trenner], ziel.Typ, zeile, Uebereinstimmung.Vermutet);
        }
        return ergebnis;

        void Hinzu(VorlagenFeld ziel, string bezeichnung, Feldtyp typ, string text, Uebereinstimmung art)
        {
            string wert = text.StartsWith(bezeichnung + ": ", StringComparison.Ordinal) ? text[(bezeichnung.Length + 2)..] : text;
            var feld = new Feld { Bezeichnung = bezeichnung, Typ = typ, Wert = wert };
            ergebnis.Add(new Feldzuordnung(feld, new Feldziel(Zielart.Vorlagenfeld, ziel), art, text));
            frei.Remove(ziel);
            rest = Notizblock.Entfernen(rest, text);
        }
    }

    /// <summary>Felder der neuen Vorlage in deren Reihenfolge, danach die behaltenen eigenen.</summary>
    public static Wechselergebnis Ausfuehren(Vorlage neu, IReadOnlyList<Feldzuordnung> zuordnungen, string notizen,
        IReadOnlyList<Notizherkunft>? herkunft = null)
    {
        if (zuordnungen.Where(z => z.Ziel.Feld is not null).GroupBy(z => z.Ziel.Feld!.Id).Any(g => g.Count() > 1))
            throw new TresorException(T("Ein Feld der neuen Vorlage ist mehrfach belegt."));
        if (zuordnungen.Any(z => z.Bisher.Sensibel && z.Ziel.Art == Zielart.Notizen))
            throw new TresorException(T("Sensible Inhalte können nicht in die Notizen übernommen werden."));

        var felder = neu.Felder.Select(v => zuordnungen.FirstOrDefault(z => z.Ziel.Feld?.Id == v.Id) is not { } z
            ? v.AlsFeld(verknuepfen: true)
            : new Feld
            {
                Id = z.Bisher.Id, Bezeichnung = v.Bezeichnung, Typ = v.Typ, Wert = z.Bisher.Wert, VorlagenFeldId = v.Id,
                Sensibel = v.Sensibel || z.Bisher.Sensibel, // Verdecktes nie durch den Wechsel aufdecken
            }).ToList();

        felder.AddRange(zuordnungen.Where(z => z.Ziel.Art == Zielart.EigenesFeld).Select(z => new Feld
        {
            Id = z.Bisher.Id, Bezeichnung = z.Bisher.Bezeichnung, Typ = z.Bisher.Typ, Sensibel = z.Bisher.Sensibel, Wert = z.Bisher.Wert,
        }));

        foreach (var z in zuordnungen.Where(z => z.AusNotizen is not null && z.Ziel.Art != Zielart.Notizen))
            notizen = Notizblock.Entfernen(notizen, z.AusNotizen!);

        var neue = zuordnungen.Where(z => z.Ziel.Art == Zielart.Notizen && z.AusNotizen is null)
            .Select(z => new Notizherkunft(z.Bisher.Bezeichnung, z.Bisher.Typ,
                (string.IsNullOrWhiteSpace(z.Bisher.Bezeichnung) ? z.Bisher.Wert : $"{z.Bisher.Bezeichnung}: {z.Bisher.Wert}").TrimEnd())).ToList();
        notizen = string.Join("\n", new[] { notizen.TrimEnd() }.Concat(neue.Select(n => n.Text)).Where(t => t.Length > 0));
        return new Wechselergebnis(felder, notizen, [.. (herkunft ?? []).Concat(neue).Where(h => Notizblock.Finden(notizen, h.Text) >= 0)]);
    }

    private static bool Gleich(string a, string b) => string.Equals(a.Trim(), b.Trim(), StringComparison.CurrentCultureIgnoreCase);
    private static bool Enthalten(string[] gruppe, string text) => gruppe.Any(g => Gleich(g, text));

    private static bool TeilVon(string kurz, string lang) =>
        kurz.Trim().Length >= 4 && lang.Contains(kurz.Trim(), StringComparison.CurrentCultureIgnoreCase);
}
