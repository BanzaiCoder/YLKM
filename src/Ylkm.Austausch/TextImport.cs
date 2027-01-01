using System.Text;
using Ylkm.Core;
using Ylkm.Core.Modell;
using static Ylkm.Core.Sprache;

namespace Ylkm.Austausch;

/// <summary>
/// Einfache Textlisten: Leerzeilen trennen die Einträge, die erste Zeile ist der Name, „Passwort: …“ wird ein Feld.
/// „[Banken]“ oder „# Banken“ beginnt ein Verzeichnis.
/// </summary>
public static class TextImport
{
    private const int MaxTitel = 40;

    public static Austauschdaten Lesen(string text)
    {
        var daten = new Austauschdaten();
        var ort = daten.Wurzel;
        Eintrag? offen = null;
        bool nachLeerzeile = true;
        int anzahl = 0;
        var orte = new Dictionary<string, Verzeichnis>();
        foreach (string roh in text.ReplaceLineEndings("\n").Split('\n'))
        {
            string zeile = roh.Trim();
            if (zeile.Length == 0 || zeile.All(z => z is '-' or '=' or '_' or '*' or '~'))
            {
                // Notizen dürfen Leerzeilen enthalten, sofern es danach nicht mit einem neuen Eintrag weitergeht. Im Zweifel ein neuer Eintrag.
                nachLeerzeile = true;
                continue;
            }
            if (nachLeerzeile && Verzeichnisname(zeile) is { } verzeichnis)
            {
                Fertig();
                if (!orte.TryGetValue(verzeichnis, out var gefunden))
                    daten.Wurzel.Unterverzeichnisse.Add(orte[verzeichnis] = gefunden = new Verzeichnis { Name = verzeichnis });
                ort = gefunden;
                continue;
            }

            var angabe = Angabe(zeile);
            var ziel = angabe is { } a ? CsvAustausch.FeldFuer(a.Titel) : null;
            // Ein einzelner Name mit Leerzeile gehört zu den Angaben danach
            if (nachLeerzeile && !(offen is { NurName: true } && angabe is not null && ziel!.Art != Spaltenart.Name)) Fertig();
            else if (ziel is { Art: Spaltenart.Name } && offen is not null) Fertig();
            nachLeerzeile = false;
            bool anfang = offen is null;
            offen ??= new Eintrag();
            if (angabe is not { } b)
            {
                if (anfang) offen.Name = zeile;
                else offen.Weiter(zeile);
            }
            else if (ziel!.Art == Spaltenart.Name) offen.Name = b.Wert;
            else offen.Neu(ziel, b.Wert);
        }
        Fertig();
        if (anzahl == 0) throw new TresorException(T("Die Textdatei enthält keine Einträge."));
        return daten;

        void Fertig()
        {
            if (offen is not null) ort.Schubladen.Add(offen.AlsSchublade(++anzahl));
            offen = null;
        }
    }

    private static string? Verzeichnisname(string zeile)
    {
        string name = zeile is ['[', .., ']'] ? zeile[1..^1] : zeile[0] == '#' ? zeile.TrimStart('#') : "";
        return string.IsNullOrWhiteSpace(name) ? null : name.Trim();
    }

    private static (string Titel, string Wert)? Angabe(string zeile)
    {
        int i = zeile.IndexOfAny([':', '=', '\t']);
        if (i is < 1 or > MaxTitel) return null;
        string titel = zeile[..i].Trim(), wert = zeile[(i + 1)..].Trim();
        // „https://…“ ist keine Bezeichnung
        if (titel.Length == 0 || zeile[i] == ':' && wert.StartsWith("//", StringComparison.Ordinal) || !titel.Any(char.IsLetter)) return null;
        return (titel, wert);
    }

    private sealed class Eintrag
    {
        private readonly List<(Spalte Ziel, StringBuilder Wert)> _angaben = [];
        private readonly StringBuilder _rest = new();
        public string Name { get; set; } = "";
        public bool NurName => Name.Length > 0 && _angaben.Count == 0 && _rest.Length == 0;

        public void Neu(Spalte ziel, string wert) => _angaben.Add((ziel, new StringBuilder(wert)));

        /// <summary>
        /// Eine Zeile ohne Bezeichnung setzt eine Notiz fort. Alles andere kommt verdeckt in ein eigenes Feld,
        /// es könnte ein Passwort sein.
        /// </summary>
        public void Weiter(string zeile)
        {
            var ort = _angaben is [.., var letzte] && letzte.Ziel.Art == Spaltenart.Notizen ? letzte.Wert : _rest;
            if (ort.Length > 0) ort.Append('\n');
            ort.Append(zeile);
        }

        public Tresorschublade AlsSchublade(int nummer)
        {
            var felder = new List<Feld>();
            foreach (var (z, w) in _angaben)
                if (z.Art == Spaltenart.Feld && w.Length > 0)
                    felder.Add(new Feld { Bezeichnung = z.Bezeichnung, Typ = z.Typ, Sensibel = z.Sensibel, Wert = Feldpruefung.Vereinheitlichen(z.Typ, w.ToString()) });
            if (_rest.Length > 0) felder.Add(new Feld { Bezeichnung = T("Weitere Angaben"), Typ = Feldtyp.TextMehrzeilig, Sensibel = true, Wert = _rest.ToString() });
            return new Tresorschublade
            {
                Name = Name.Length > 0 ? Name : CsvAustausch.Ersatzname(felder) ?? F($"Eintrag {nummer}"),
                Felder = felder,
                Notizen = string.Join("\n", _angaben.Where(a => a.Ziel.Art == Spaltenart.Notizen).Select(a => a.Wert)),
            };
        }
    }
}
