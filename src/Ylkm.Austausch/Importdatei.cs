using System.Text;
using Ylkm.Core;
using Ylkm.Core.Speicherung;
using static Ylkm.Core.Sprache;

namespace Ylkm.Austausch;

/// <summary>Eingelesene Importdatei: fertige Daten aus XML oder HTML, sonst eine Tabelle mit noch offener Zuordnung.</summary>
public sealed record Importdatei(Austauschdaten? Daten, Tabelle? Tabelle)
{
    /// <summary>Noch verschlüsselter Inhalt einer KeePass-Datei, für <see cref="KdbxImport"/>.</summary>
    public byte[]? Kdbx { get; private init; }

    public const int MaxGroesse = 50_000_000;

    /// <summary>Entscheidet nach dem Inhalt, nicht nach der Dateiendung.</summary>
    public static Importdatei Lesen(string pfad)
    {
        using var datei = File.OpenRead(pfad);
        return Lesen(datei, pfad);
    }

    /// <param name="dateiname">Nur eine .txt-Datei darf auch eine einfache Liste sein, eine fehlerhafte Tabelle soll nicht als solche durchgehen.</param>
    public static Importdatei Lesen(Stream datei, string dateiname)
    {
        // Die Größe ist nicht bei jeder Quelle vorher bekannt
        byte[] inhalt = Dateihilfe.BegrenztLesen(datei, MaxGroesse) ?? throw new TresorException(T("Die Datei ist zu groß für einen Import."));
        if (KdbxImport.Erkennt(inhalt)) return new Importdatei(null, null) { Kdbx = inhalt };
        var kodierung = inhalt switch { [0xFF, 0xFE, ..] => Encoding.Unicode, [0xFE, 0xFF, ..] => Encoding.BigEndianUnicode, _ => Encoding.UTF8 };
        string anfang = kodierung.GetString(inhalt, 0, Math.Min(inhalt.Length, 400)).TrimStart('\uFEFF', ' ', '\r', '\n', '\t');
        if (anfang.StartsWith("<!DOCTYPE html", StringComparison.OrdinalIgnoreCase) || anfang.StartsWith("<html", StringComparison.OrdinalIgnoreCase))
            return new Importdatei(HtmlAustausch.Lesen(new MemoryStream(inhalt)), null);
        if (anfang.StartsWith('<')) return new Importdatei(XmlAustausch.Lesen(new MemoryStream(inhalt)), null);
        return dateiname.EndsWith(".txt", StringComparison.OrdinalIgnoreCase) && !CsvAustausch.SiehtAusWieTabelle(inhalt)
            ? new Importdatei(TextImport.Lesen(CsvAustausch.Entschluesseln(inhalt)), null)
            : new Importdatei(null, CsvAustausch.Lesen(inhalt));
    }
}
