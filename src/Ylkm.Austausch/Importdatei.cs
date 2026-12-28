using System.Text;
using Ylkm.Core;

namespace Ylkm.Austausch;

/// <summary>Eingelesene Importdatei: fertige Daten aus XML oder HTML, sonst eine Tabelle mit noch offener Zuordnung.</summary>
public sealed record Importdatei(Austauschdaten? Daten, Tabelle? Tabelle)
{
    public const int MaxGroesse = 50_000_000;

    /// <summary>Entscheidet nach dem Inhalt, nicht nach der Dateiendung.</summary>
    public static Importdatei Lesen(string pfad)
    {
        if (new FileInfo(pfad).Length > MaxGroesse) throw new TresorException("Die Datei ist zu groß für einen Import.");
        byte[] inhalt = File.ReadAllBytes(pfad);
        string anfang = Encoding.UTF8.GetString(inhalt, 0, Math.Min(inhalt.Length, 200)).TrimStart('\uFEFF', ' ', '\r', '\n', '\t');
        if (anfang.StartsWith("<!DOCTYPE html", StringComparison.OrdinalIgnoreCase) || anfang.StartsWith("<html", StringComparison.OrdinalIgnoreCase))
            return new Importdatei(HtmlAustausch.Lesen(new MemoryStream(inhalt)), null);
        if (anfang.StartsWith('<')) return new Importdatei(XmlAustausch.Lesen(new MemoryStream(inhalt)), null);
        return new Importdatei(null, CsvAustausch.Lesen(inhalt));
    }
}
