using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Media;

namespace Ylkm.UI.ViewModels;

/// <summary>Ein Absatz eines Lizenztextes. Der Wortlaut bleibt, nur die festen Zeilenumbrüche der Datei entfallen.</summary>
/// <param name="IstTitellinie">Linie aus Gleichheitszeichen über oder unter dem Titel eines Bestandteils.</param>
public sealed record Textabsatz(string Text, Thickness Rand, TextAlignment Ausrichtung, bool IstLinie = false, bool IstTitellinie = false)
{
    public TextWrapping Umbruch => IstLinie ? TextWrapping.NoWrap : TextWrapping.Wrap;
}

/// <summary>Setzt Texte mit festen Zeilenumbrüchen in fließende Absätze um, damit sie die Breite des Fensters nutzen.</summary>
public static partial class Lizenztext
{
    private const double Absatzabstand = 9;

    /// <summary>Kürzere Zeilen enden absichtlich dort, etwa bei Namen und Adressen.</summary>
    private const int VolleZeile = 60;

    [GeneratedRegex(@"^\s*([=\-_*~#])\1{4,}/?\s*$")]
    private static partial Regex Linie { get; }

    [GeneratedRegex(@"^={78}\s*$")]
    private static partial Regex LangeLinie { get; }

    [GeneratedRegex(@"^\d{1,2}\. ")]
    private static partial Regex Bestandteil { get; }

    [GeneratedRegex(@"^([*\-•o]|\d{1,2}(\.\d+)*\.|\(?[a-zA-Z]\)|\(\d+\)|\((ii|iii|iv|vi|vii|viii|ix)\))\s+\S")]
    private static partial Regex Aufzaehlung { get; }

    [GeneratedRegex(@"^(Copyright\b|\([cC]\) (Copyright|\d{4})|©|https?://)")]
    private static partial Regex EigeneZeile { get; }

    [GeneratedRegex(@"\s{2,}")]
    private static partial Regex Leerraum { get; }

    public static IReadOnlyList<Textabsatz> Aufbereiten(string text)
    {
        string[] zeilen = text.ReplaceLineEndings("\n").Split('\n');
        var ergebnis = new List<Textabsatz>();
        var block = new List<string>();
        bool abstand = false, imTitel = false;

        for (int i = 0; i < zeilen.Length; i++)
        {
            string z = zeilen[i].TrimEnd();
            if (Linie.IsMatch(z))
            {
                BlockAbschliessen();
                bool titellinie = LangeLinie.IsMatch(z) && (imTitel || i + 1 < zeilen.Length && Bestandteil.IsMatch(zeilen[i + 1]));
                if (titellinie) imTitel = !imTitel;
                // Titellinien reichen immer über die ganze Breite, zu viel wird abgeschnitten
                Hinzufuegen(titellinie ? new string('=', 200) : z.Trim(), TextAlignment.Left, 0, linie: true, titellinie: titellinie);
            }
            else if (z.Length == 0)
            {
                BlockAbschliessen();
                abstand = true;
            }
            else if (imTitel) Hinzufuegen(z.Trim(), TextAlignment.Left, 0);
            else block.Add(z);
        }
        BlockAbschliessen();
        return ergebnis;

        void Hinzufuegen(string inhalt, TextAlignment ausrichtung, double einzug, bool linie = false, bool titellinie = false)
        {
            ergebnis.Add(new Textabsatz(inhalt, new Thickness(einzug, abstand && ergebnis.Count > 0 ? Absatzabstand : 0, 0, 0), ausrichtung, linie, titellinie));
            abstand = false;
        }

        void BlockAbschliessen()
        {
            if (block.Count == 0) return;
            var teile = OhneKommentarzeichen(block);
            block.Clear();
            foreach (var teil in teile)
            {
                if (teil.Count == 0) abstand = true;
                else Absaetze(teil);
            }
        }

        void Absaetze(List<string> teil)
        {
            if (teil.All(z => Einrueckung(z) >= 10 && z.Trim().Length < VolleZeile))
            {
                foreach (string z in teil) Hinzufuegen(z.Trim(), TextAlignment.Center, 0);
                return;
            }
            var absatz = new List<string> { teil[0] };
            foreach (string z in teil.Skip(1))
            {
                if (!GehtWeiter(absatz[0].Trim(), absatz[^1].Trim(), z.Trim())) Ablegen();
                absatz.Add(z);
            }
            Ablegen();

            void Ablegen()
            {
                int einrueckung = absatz.Min(Einrueckung);
                Hinzufuegen(Leerraum.Replace(string.Join(' ', absatz.Select(z => z.Trim())), " "), TextAlignment.Justify, einrueckung >= 4 ? Math.Min(einrueckung, 8) * 4 : 0);
                absatz.Clear();
            }
        }
    }

    /// <summary>Ist der Umbruch zwischen diesen Zeilen nur dem Zeilenende geschuldet?</summary>
    private static bool GehtWeiter(string erste, string davor, string danach)
    {
        if (Aufzaehlung.IsMatch(danach) && (danach[0] is '*' or '-' or '•' or 'o' || davor[^1] is '.' or ';' or ':' or ',' || davor.EndsWith(" and", StringComparison.Ordinal) || davor.EndsWith(" or", StringComparison.Ordinal)))
            return false;
        // Zwei Punkte derselben Aufzählung
        if (char.IsAsciiDigit(danach[0]) && Aufzaehlung.IsMatch(danach) && char.IsAsciiDigit(erste[0]) && Aufzaehlung.IsMatch(erste)) return false;
        if (danach.StartsWith("All rights reserved", StringComparison.OrdinalIgnoreCase) && EigeneZeile.IsMatch(davor)) return false;
        bool voll = davor.Length + 1 + danach.Split(' ')[0].Length >= VolleZeile;
        if (EigeneZeile.IsMatch(danach)) return voll && danach.StartsWith("http", StringComparison.Ordinal) && !davor.Contains("://", StringComparison.Ordinal);
        if (EigeneZeile.IsMatch(davor) && char.IsUpper(danach[0])) return false;
        // Haftungsausschlüsse in Großbuchstaben sind oft ungleichmäßig umbrochen
        if (davor.Length > 25 && davor[^1] != '.' && IstGross(davor) && IstGross(danach)) return true;
        return voll || (char.IsLower(danach[0]) && !davor.Contains("://", StringComparison.Ordinal));
    }

    private static bool IstGross(string text) => text.Any(char.IsUpper) && !text.Any(char.IsLower);

    /// <summary>Aus dem Quellcode übernommene Hinweise tragen vor jeder Zeile „//“, „#“ oder „*“.</summary>
    private static List<List<string>> OhneKommentarzeichen(List<string> block)
    {
        var teile = new List<List<string>> { new() };
        var kern = block.Select(z => z.TrimStart()).ToList();
        bool klammer = kern[0].StartsWith("/*", StringComparison.Ordinal);
        string? zeichen = klammer ? "*" : kern[0].StartsWith("//", StringComparison.Ordinal) ? "//" : new[] { "#", "*" }.FirstOrDefault(k => kern.Count > 2 && kern.TrueForAll(z => z.StartsWith(k, StringComparison.Ordinal)));
        // Aufzählungspunkte sind keine Kommentarzeichen
        if (zeichen == "*" && !klammer && !kern.Contains("*")) zeichen = null;
        if (zeichen is null) return [[.. block]];

        foreach (string z in kern)
        {
            string rest = klammer && z.StartsWith("/*", StringComparison.Ordinal) ? z.TrimStart('/', '*') : z.StartsWith(zeichen, StringComparison.Ordinal) ? z[zeichen.Length..] : z;
            if (klammer && z.EndsWith("*/", StringComparison.Ordinal)) rest = rest.TrimEnd('/', '*');
            if (rest.Trim().Length > 0) teile[^1].Add(rest.TrimEnd());
            else teile.AddRange([[], []]);
        }
        // Manche Hinweise sind doppelt auskommentiert, etwa mit „# *“
        return zeichen == "*" ? teile
            : [.. teile.SelectMany(t => t.Count > 0 && t[0].TrimStart().StartsWith("/*", StringComparison.Ordinal) ? OhneKommentarzeichen(t) : [t])];
    }

    private static int Einrueckung(string zeile) => zeile.Length - zeile.TrimStart().Length;
}
