using System.Text;
using Ylkm.Core;
using Ylkm.Core.Modell;
using static Ylkm.Core.Sprache;

namespace Ylkm.Austausch;

/// <summary>Eingelesene CSV-Datei. Jede Zeile hat so viele Zellen wie der Kopf.</summary>
public sealed record Tabelle(IReadOnlyList<string> Kopf, IReadOnlyList<string[]> Zeilen);

public enum Spaltenart { Feld, Name, Verzeichnis, Vorlage, Notizen, Weglassen }

/// <summary>Was mit einer Spalte beim Import geschieht.</summary>
/// <param name="Bezeichnung">Name des Feldes, nur bei <see cref="Spaltenart.Feld"/>.</param>
public sealed record Spalte(Spaltenart Art, string Bezeichnung, Feldtyp Typ, bool Sensibel);

/// <summary>
/// Eine Zeile je Tresorschublade, eine Spalte je Feldbezeichnung. Für Tabellenprogramme und andere Passwort-Manager.
/// Feldtypen und der Aufbau der Vorlagen gehen dabei verloren.
/// </summary>
public static class CsvAustausch
{
    private const string Verzeichnisspalte = "Verzeichnis", Namensspalte = "Tresorschublade", Vorlagenspalte = "Vorlage", Notizspalte = "Notizen";
    private const string Verzeichnisspalte2 = "Folder", Namensspalte2 = "Drawer", Vorlagenspalte2 = "Template", Notizspalte2 = "Notes";

    /// <summary>Überschriften eigener Dateien. Geschrieben wird in der Anzeigesprache, gelesen werden beide.</summary>
    private static readonly string[] Feste = [Verzeichnisspalte, Namensspalte, Vorlagenspalte, Notizspalte, Verzeichnisspalte2, Namensspalte2, Vorlagenspalte2, Notizspalte2];

    private const int MaxSpalten = 1000, MaxZellen = 10_000_000;

    // ---- Schreiben ----

    public static void Schreiben(Stream ziel, Austauschdaten daten)
    {
        var zeilen = new List<(string Pfad, Tresorschublade Schublade, List<(string Spalte, string Wert)> Felder)>();
        Sammeln(daten.Wurzel, "");

        // Reihenfolge der Vorlagen, danach eigene Felder, wie sie auftauchen
        var benutzt = zeilen.SelectMany(z => z.Felder.Select(f => f.Spalte)).ToHashSet(StringComparer.CurrentCultureIgnoreCase);
        var spalten = daten.Vorlagen.SelectMany(v => v.Felder.Select(f => f.Bezeichnung)).Where(benutzt.Contains)
            .Concat(zeilen.SelectMany(z => z.Felder.Select(f => f.Spalte)))
            .Except(Feste, StringComparer.CurrentCultureIgnoreCase).ToList();

        // Mit Kennung für UTF-8 und Semikolon, so öffnet auch ein deutsches Excel die Datei richtig
        using var w = new StreamWriter(ziel, new UTF8Encoding(true)) { NewLine = "\r\n" };
        Zeile(IstEnglisch ? [Verzeichnisspalte2, Namensspalte2, Vorlagenspalte2, .. spalten, Notizspalte2] : [Verzeichnisspalte, Namensspalte, Vorlagenspalte, .. spalten, Notizspalte]);
        foreach (var (pfad, s, felder) in zeilen)
        {
            var werte = felder.ToDictionary(f => f.Spalte, f => f.Wert, StringComparer.CurrentCultureIgnoreCase);
            Zeile([pfad, s.Name, daten.Vorlagen.Find(v => v.Id == s.VorlageId)?.Name ?? "",
                .. spalten.Select(k => werte.GetValueOrDefault(k, "")), s.Notizen]);
        }

        void Zeile(IEnumerable<string> zellen) => w.WriteLine(string.Join(';', zellen.Select(z => Zelle(Entschaerft(z)))));

        static string Zelle(string wert) =>
            wert.AsSpan().ContainsAny(";,\t\"\r\n") || wert.Length > 0 && (wert[0] == ' ' || wert[^1] == ' ') ? $"\"{wert.Replace("\"", "\"\"")}\"" : wert;

        void Sammeln(Verzeichnis v, string pfad)
        {
            foreach (var s in v.Schubladen)
            {
                var vergeben = new HashSet<string>(Feste, StringComparer.CurrentCultureIgnoreCase);
                var felder = new List<(string, string)>();
                foreach (var f in s.Felder)
                {
                    string spalte = f.Bezeichnung;
                    for (int n = 2; !vergeben.Add(spalte); n++) spalte = $"{f.Bezeichnung} ({n})";
                    felder.Add((spalte, f.Wert));
                }
                zeilen.Add((pfad, s, felder));
            }
            foreach (var u in v.Unterverzeichnisse) Sammeln(u, pfad.Length == 0 ? u.Name : pfad + Tresorsuche.Trenner + u.Name);
        }
    }

    /// <summary>
    /// Ein Tabellenprogramm würde solche Inhalte als Formel ausführen, etwa =HYPERLINK(…) oder =cmd|…, und könnte dabei Daten verschicken.
    /// Ein Apostroph davor verhindert das. Nur bei Formeln, die etwas aufrufen können: Passwörter und Telefonnummern wie +49 oder
    /// -abc sollen in anderen Passwort-Managern unverändert ankommen.
    /// </summary>
    internal static string Entschaerft(string wert) => IstFormel(wert.AsSpan().TrimStart('\'')) ? "'" + wert : wert;

    /// <summary>Macht <see cref="Entschaerft"/> bei Dateien von YLKM wieder rückgängig.</summary>
    internal static string Urspruenglich(string wert) => wert.StartsWith('\'') && IstFormel(wert.AsSpan().TrimStart('\'')) ? wert[1..] : wert;

    private static bool IstFormel(ReadOnlySpan<char> wert) => wert.Length > 0 && "=+-@\t\r".Contains(wert[0]) && wert.ContainsAny('(', '|', '!');

    // ---- Lesen ----

    /// <exception cref="TresorException">Die Datei hat nicht den Aufbau einer Tabelle mit Überschriften.</exception>
    public static Tabelle Lesen(byte[] datei)
    {
        string text = Entschluesseln(datei);
        // Welches Trennzeichen passt, zeigen schon die ersten Zeilen
        const int probe = 200;
        var besteZeilen = new[] { ';', ',', '\t', '|' }.Select(t => (Trenner: t, Zeilen: Zerlegen(text, t, probe))).Where(z => z.Zeilen is { Count: > 0 })
            .OrderByDescending(z => z.Zeilen![0].Count > 1 ? z.Zeilen.Count(r => r.Count == z.Zeilen[0].Count) / (double)z.Zeilen.Count : 0)
            .ThenByDescending(z => z.Zeilen![0].Count).Select(z => z.Zeilen!.Count < probe ? z.Zeilen : Zerlegen(text, z.Trenner, int.MaxValue)).FirstOrDefault()
            ?? throw new TresorException(T("Die Datei ist leer oder keine gültige CSV-Datei."));

        int breite = besteZeilen[0].Count;
        if (breite < 2)
            throw new TresorException(T("Diese CSV-Datei hat nur eine Spalte. Nötig ist eine Tabelle mit Überschriften, zum Beispiel Name, Benutzername und Passwort."));
        if (besteZeilen.Count < 2) throw new TresorException(T("Die CSV-Datei enthält nur Überschriften und keine Einträge."));

        // Fehlende Zellen werden ergänzt, wenige lange Zeilen dürfen das nicht vervielfachen
        if (breite > MaxSpalten || (long)breite * besteZeilen.Count > MaxZellen) throw new TresorException(T("Die Datei ist zu groß für einen Import."));

        var zeilen = new List<string[]>();
        for (int i = 1; i < besteZeilen.Count; i++)
        {
            var zeile = besteZeilen[i];
            if (zeile.Skip(breite).Any(z => z.Length > 0) || zeile.Count < 2)
                throw new TresorException(F($"Eintrag {i} der CSV-Datei hat {zeile.Count} statt {breite} Spalten. Der Aufbau passt nicht für einen Import."));
            zeilen.Add([.. zeile.Take(breite), .. Enumerable.Repeat("", Math.Max(0, breite - zeile.Count))]);
        }
        var tabelle = new Tabelle([.. besteZeilen[0].Select((k, i) => k.Trim().Length > 0 ? k.Trim() : F($"Spalte {i + 1}"))], zeilen);
        return !IstEigene(tabelle) ? tabelle
            : new Tabelle([.. tabelle.Kopf.Select(Urspruenglich)], [.. zeilen.Select(z => z.Select(Urspruenglich).ToArray())]);
    }

    /// <summary>Für Textdateien: Tabelle mit mindestens zwei bekannten Überschriften, sonst ist es eine einfache Liste.</summary>
    public static bool SiehtAusWieTabelle(byte[] datei)
    {
        try
        {
            var tabelle = Lesen(datei);
            return IstEigene(tabelle) || tabelle.Kopf.Count(k => Bekannt.Any(b => b.Koepfe.Contains(k, StringComparer.OrdinalIgnoreCase))) >= 2;
        }
        catch (TresorException) { return false; }
    }

    /// <summary>Was ein Feld mit dieser Überschrift aus einem anderen Programm wahrscheinlich bedeutet.</summary>
    internal static Spalte FeldFuer(string kopf)
    {
        var ziel = Bekannt.FirstOrDefault(b => b.Koepfe.Contains(kopf, StringComparer.OrdinalIgnoreCase)).Ziel;
        if (ziel is { Art: Spaltenart.Feld or Spaltenart.Name or Spaltenart.Notizen }) return ziel with { Bezeichnung = T(ziel.Bezeichnung) };
        var typ = TypErraten(kopf);
        return new Spalte(Spaltenart.Feld, kopf, typ, typ.IstStandardmaessigSensibel());
    }

    internal static string Entschluesseln(byte[] datei)
    {
        if (datei.AsSpan().StartsWith((ReadOnlySpan<byte>)[0xFF, 0xFE])) return Encoding.Unicode.GetString(datei, 2, datei.Length - 2);
        if (datei.AsSpan().StartsWith((ReadOnlySpan<byte>)[0xFE, 0xFF])) return Encoding.BigEndianUnicode.GetString(datei, 2, datei.Length - 2);
        int start = datei.AsSpan().StartsWith((ReadOnlySpan<byte>)[0xEF, 0xBB, 0xBF]) ? 3 : 0;
        string text;
        try { text = new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(datei, start, datei.Length - start); }
        catch (DecoderFallbackException) { text = CodePagesEncodingProvider.Instance.GetEncoding(1252)!.GetString(datei); } // ältere Windows-Programme
        if (text.Contains('\0')) throw new TresorException(T("Die Datei ist keine CSV-Datei."));
        return text;
    }

    /// <returns>null, wenn ein Anführungszeichen nicht geschlossen wird.</returns>
    private static List<List<string>>? Zerlegen(string text, char trenner, int hoechstens)
    {
        var zeilen = new List<List<string>>();
        var zeile = new List<string>();
        var zelle = new StringBuilder();
        bool inAnfuehrung = false, warAnfuehrung = false;
        for (int i = 0; i < text.Length && zeilen.Count < hoechstens; i++)
        {
            char z = text[i];
            if (inAnfuehrung)
            {
                if (z != '"') zelle.Append(z);
                else if (i + 1 < text.Length && text[i + 1] == '"') { zelle.Append('"'); i++; }
                else inAnfuehrung = false;
            }
            else if (z == '"' && zelle.Length == 0 && !warAnfuehrung) inAnfuehrung = warAnfuehrung = true;
            else if (z == trenner) ZelleFertig();
            else if (z is '\r' or '\n')
            {
                if (z == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
                ZeileFertig();
            }
            else zelle.Append(z);
        }
        if (inAnfuehrung) return null;
        if (zelle.Length > 0 || zeile.Count > 0) ZeileFertig();
        return zeilen;

        void ZelleFertig()
        {
            zeile.Add(zelle.ToString());
            zelle.Clear();
            warAnfuehrung = false;
        }

        void ZeileFertig()
        {
            ZelleFertig();
            if (zeile.Any(c => !string.IsNullOrWhiteSpace(c))) zeilen.Add(zeile);
            zeile = [];
        }
    }

    // ---- Spalten zuordnen ----

    private static readonly (string[] Koepfe, Spalte Ziel)[] Bekannt =
    [
        ([Namensspalte, Namensspalte2, "title", "titel", "name", "account", "eintrag", "item", "bezeichnung"], new(Spaltenart.Name, "", Feldtyp.Text, false)),
        ([Verzeichnisspalte, "group", "gruppe", "folder", "ordner", "grouping", "kategorie", "category"], new(Spaltenart.Verzeichnis, "", Feldtyp.Text, false)),
        ([Vorlagenspalte, Vorlagenspalte2], new(Spaltenart.Vorlage, "", Feldtyp.Text, false)),
        ([Notizspalte, "notes", "note", "extra", "comment", "comments", "kommentar", "anmerkung", "bemerkung"], new(Spaltenart.Notizen, "", Feldtyp.Text, false)),
        (["url", "uri", "website", "web site", "webseite", "webadresse", "adresse"], new(Spaltenart.Feld, "Webadresse", Feldtyp.Webadresse, false)),
        (["username", "user name", "user", "login name", "login", "benutzername", "benutzer"], new(Spaltenart.Feld, "Benutzername", Feldtyp.Text, false)),
        (["password", "passwort", "kennwort"], new(Spaltenart.Feld, "Passwort", Feldtyp.Passwort, true)),
        (["email", "e-mail", "mail"], new(Spaltenart.Feld, "E-Mail", Feldtyp.Email, false)),
        (["totp", "otp", "otpauth", "authenticator key"], new(Spaltenart.Feld, "TOTP", Feldtyp.Passwort, true)),
        (["phone", "telefon", "telefonnummer", "mobile", "handy"], new(Spaltenart.Feld, "Telefonnummer", Feldtyp.Telefonnummer, false)),
        (["favorite", "fav", "favorit", "reprompt", "type", "guid", "uuid", "icon", "httprealm", "formactionorigin", "timecreated", "timelastused",
            "timepasswordchanged", "last modified", "created", "last used"], new(Spaltenart.Weglassen, "", Feldtyp.Text, false)),
    ];

    /// <summary>Stammt die Tabelle aus einem Export von YLKM?</summary>
    public static bool IstEigene(Tabelle t) => t.Kopf.Contains(Namensspalte) && t.Kopf.Contains(Verzeichnisspalte)
        || t.Kopf.Contains(Namensspalte2) && t.Kopf.Contains(Verzeichnisspalte2);

    /// <summary>Vorschlag für jede Spalte anhand der Überschrift, zur Kontrolle durch den Benutzer.</summary>
    public static IReadOnlyList<Spalte> Vorschlagen(Tabelle tabelle, IReadOnlyList<Vorlage> vorlagen)
    {
        bool eigene = IstEigene(tabelle);
        var ergebnis = new List<Spalte>();
        for (int i = 0; i < tabelle.Kopf.Count; i++)
        {
            string kopf = tabelle.Kopf[i];
            string schluessel = kopf.StartsWith("login_", StringComparison.OrdinalIgnoreCase) ? kopf[6..] : kopf;
            var ziel = Bekannt.FirstOrDefault(b => b.Koepfe.Contains(schluessel, StringComparer.OrdinalIgnoreCase)).Ziel;

            // In eigenen Dateien ist jede übrige Spalte ein Feld mit genau diesem Namen
            if (eigene && !Feste.Contains(kopf)) ziel = null;
            if (ziel is { Art: Spaltenart.Name or Spaltenart.Verzeichnis or Spaltenart.Vorlage or Spaltenart.Notizen } && ergebnis.Any(e => e.Art == ziel.Art)) ziel = null;
            if (ziel is null)
            {
                bool leer = tabelle.Zeilen.All(z => string.IsNullOrWhiteSpace(z[i]));
                var feld = vorlagen.SelectMany(v => v.Felder).FirstOrDefault(f => string.Equals(f.Bezeichnung, kopf, StringComparison.CurrentCultureIgnoreCase));
                var typ = feld?.Typ ?? TypErraten(kopf);
                ziel = new Spalte(leer && !eigene ? Spaltenart.Weglassen : Spaltenart.Feld, kopf, typ, feld?.Sensibel ?? typ.IstStandardmaessigSensibel());
            }
            ergebnis.Add(ziel with { Bezeichnung = T(ziel.Bezeichnung) });
        }
        return ergebnis;
    }

    private static Feldtyp TypErraten(string kopf)
    {
        bool Wort(string wort) => kopf.Split(' ', '-', '_', '/').Any(t => t.Equals(wort, StringComparison.OrdinalIgnoreCase));
        bool Hat(params string[] teile) => teile.Any(t => kopf.Contains(t, StringComparison.OrdinalIgnoreCase));
        return Hat("passw", "kennwort", "secret", "geheim", "cvv", "cvc", "private key", "token", "puk") ? Feldtyp.Passwort
            : kopf.Split(' ', '-', '_').Any(t => t.Equals("pin", StringComparison.OrdinalIgnoreCase)) ? Feldtyp.Pin
            : Hat("iban") ? Feldtyp.Iban
            : Hat("swift") || Wort("bic") ? Feldtyp.Bic
            : Wort("mac") ? Feldtyp.MacAdresse
            : Wort("ip") || Wort("ipv4") || Wort("ipv6") ? Feldtyp.IpAdresse
            : Hat("kartennummer", "card number", "creditcard") ? Feldtyp.Kreditkartennummer
            : Hat("mail") ? Feldtyp.Email
            : Hat("url", "website", "webseite") ? Feldtyp.Webadresse
            : Hat("phone", "telefon") ? Feldtyp.Telefonnummer
            : Feldtyp.Text;
    }

    /// <returns>Was an der Zuordnung nicht stimmt, oder null.</returns>
    public static string? Pruefen(IReadOnlyList<Spalte> spalten)
    {
        foreach (var (art, name) in new[] { (Spaltenart.Name, T("Name")), (Spaltenart.Verzeichnis, T("Verzeichnis")), (Spaltenart.Vorlage, T("Vorlage")), (Spaltenart.Notizen, T("Notizen")) })
            if (spalten.Count(s => s.Art == art) > 1) return F($"„{name}“ ist mehreren Spalten zugeordnet.");
        if (spalten.All(s => s.Art is not Spaltenart.Feld)) return T("Mindestens eine Spalte muss ein Feld werden.");
        if (spalten.Any(s => s.Art == Spaltenart.Feld && string.IsNullOrWhiteSpace(s.Bezeichnung))) return T("Bitte jedem Feld eine Bezeichnung geben.");
        return null;
    }

    /// <param name="vorlagen">Vorlagen des Zieltresors, für die Spalte „Vorlage“.</param>
    /// <param name="standard">Vorlage für Einträge ohne eigene Angabe oder null.</param>
    public static Austauschdaten Umsetzen(Tabelle tabelle, IReadOnlyList<Spalte> spalten, IReadOnlyList<Vorlage> vorlagen, Vorlage? standard)
    {
        if (Pruefen(spalten) is { } fehler) throw new TresorException(fehler);
        var daten = new Austauschdaten();
        var orte = new Dictionary<(Verzeichnis Eltern, string Name), Verzeichnis>();
        bool eigene = IstEigene(tabelle);
        var pfade = tabelle.Zeilen.Select(z => Pfad(Zelle(z, Spaltenart.Verzeichnis))).ToList();
        bool ohneRoot = !eigene && pfade.All(p => p.Length > 0 && p[0] == "Root"); // KeePassXC stellt es jeder Gruppe voran

        for (int i = 0; i < tabelle.Zeilen.Count; i++)
        {
            var zeile = tabelle.Zeilen[i];
            var felder = new List<Feld>();
            for (int k = 0; k < spalten.Count; k++)
            {
                var s = spalten[k];
                if (s.Art != Spaltenart.Feld || string.IsNullOrWhiteSpace(zeile[k])) continue;
                var typ = s.Typ == Feldtyp.Text && zeile[k].Contains('\n') ? Feldtyp.TextMehrzeilig : s.Typ;
                felder.Add(new Feld { Bezeichnung = s.Bezeichnung.Trim(), Typ = typ, Sensibel = s.Sensibel, Wert = Feldpruefung.Vereinheitlichen(typ, zeile[k]) });
            }

            string name = Zelle(zeile, Spaltenart.Name).Trim();
            if (name.Length == 0) name = Ersatzname(felder) ?? F($"Eintrag {i + 1}");
            string notizen = Zelle(zeile, Spaltenart.Notizen).Trim();
            string vorlagenname = Zelle(zeile, Spaltenart.Vorlage).Trim();
            var vorlage = vorlagenname.Length == 0 ? standard
                : vorlagen.FirstOrDefault(v => string.Equals(v.Name, vorlagenname, StringComparison.CurrentCultureIgnoreCase));
            if (vorlage is not null)
            {
                // Was in der Vorlage kein Gegenstück hat, bleibt ein eigenes Feld
                var zuordnung = Vorlagenwechsel.Vorschlagen(felder, vorlage)
                    .Select(z => z.Ziel.Art == Zielart.Notizen ? z with { Ziel = new Feldziel(Zielart.EigenesFeld) } : z).ToList();
                felder = Vorlagenwechsel.Ausfuehren(vorlage, zuordnung, "").Felder;
                if (!daten.Vorlagen.Contains(vorlage)) daten.Vorlagen.Add(vorlage);
            }
            Ort(ohneRoot ? pfade[i][1..] : pfade[i]).Schubladen.Add(new Tresorschublade { Name = name, Felder = felder, Notizen = notizen, VorlageId = vorlage?.Id });
        }
        return daten;

        string Zelle(string[] zeile, Spaltenart art) =>
            spalten.Select((s, k) => (s, k)).Where(x => x.s.Art == art).Select(x => zeile[x.k]).FirstOrDefault() ?? "";

        string[] Pfad(string text) => [.. (eigene ? text.Split(Tresorsuche.Trenner) : text.Split('/', '\\')).Select(t => t.Trim()).Where(t => t.Length > 0)];

        Verzeichnis Ort(string[] pfad)
        {
            Xml.TiefePruefen(pfad.Length + 1);
            var ort = daten.Wurzel;
            foreach (string teil in pfad)
            {
                if (!orte.TryGetValue((ort, teil), out var naechster))
                {
                    orte[(ort, teil)] = naechster = new Verzeichnis { Name = teil };
                    ort.Unterverzeichnisse.Add(naechster);
                }
                ort = naechster;
            }
            return ort;
        }
    }

    /// <summary>Einträge ohne Namen heißen wie ihre Webseite.</summary>
    internal static string? Ersatzname(List<Feld> felder) =>
        felder.Find(f => f.Typ == Feldtyp.Webadresse) is { } adresse && Uri.TryCreate(adresse.Wert, UriKind.Absolute, out var uri) && uri.Host.Length > 0
            ? uri.Host : null;
}
