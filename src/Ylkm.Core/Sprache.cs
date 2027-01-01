using System.Collections.Frozen;
using System.Globalization;

namespace Ylkm.Core;

/// <summary>
/// Anzeigesprache. Die deutschen Texte stehen im Quelltext und sind zugleich der Schlüssel für die Übersetzung
/// in „Daten/texte-en.txt“. Fehlt dort etwas, erscheint der deutsche Text.
/// </summary>
public static class Sprache
{
    public const string Deutsch = "de", Englisch = "en";

    private static readonly Lazy<FrozenDictionary<string, string>> Uebersetzung = new(Lesen);
    private static FrozenDictionary<string, string>? _gilt;

    public static bool IstEnglisch => _gilt is not null;
    public static string Kuerzel => IstEnglisch ? Englisch : Deutsch;

    /// <param name="kuerzel">„de“ oder „en“. Sonst wie das System: Deutsch auf deutschen Geräten, Englisch auf allen anderen.</param>
    public static void Setzen(string? kuerzel)
    {
        if (kuerzel is not (Deutsch or Englisch)) kuerzel = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == Deutsch ? Deutsch : Englisch;
        _gilt = kuerzel == Englisch ? Uebersetzung.Value : null;
    }

    /// <summary>Text in der Anzeigesprache.</summary>
    public static string T(string deutsch) => _gilt is { } u && u.TryGetValue(deutsch, out string? fremd) ? fremd : deutsch;

    /// <summary>Text mit eingesetzten Werten. Schlüssel ist die Fassung mit {0}, {1} und so weiter.</summary>
    public static string F(FormattableString deutsch) => string.Format(CultureInfo.InvariantCulture, T(deutsch.Format), deutsch.GetArguments());

    internal static IReadOnlyDictionary<string, string> Woerterbuch => Uebersetzung.Value;

    /// <summary>Je Zeile deutscher und englischer Text, getrennt durch einen Tabulator.</summary>
    private static FrozenDictionary<string, string> Lesen()
    {
        using var quelle = new StreamReader(typeof(Sprache).Assembly.GetManifestResourceStream("texte-en.txt")!);
        var ergebnis = new Dictionary<string, string>();
        while (quelle.ReadLine() is { } zeile)
            if (zeile.Split('\t') is [var de, var en]) ergebnis[de] = en;
        return ergebnis.ToFrozenDictionary();
    }
}
