using System.Globalization;
using System.Runtime.InteropServices;
using System.Xml;
using System.Xml.Linq;
using Ylkm.Core;
using Ylkm.Core.Modell;
using static Ylkm.Core.Sprache;

namespace Ylkm.Austausch;

/// <summary>Inhalt einer Austauschdatei. Unverschlüsselt, der Papierkorb ist nie dabei.</summary>
public sealed class Austauschdaten
{
    public Verzeichnis Wurzel { get; init; } = new() { Name = "Tresor" };
    public List<Vorlage> Vorlagen { get; init; } = [];

    /// <summary>Was beim Einlesen nicht übernommen wurde, für den Benutzer. Sonst null.</summary>
    public string? Hinweis { get; set; }

    public int AnzahlSchubladen => Zaehlen(Wurzel, v => v.Schubladen.Count);
    public int AnzahlVerzeichnisse => Zaehlen(Wurzel, v => v.Unterverzeichnisse.Count);

    public static Austauschdaten Aus(TresorDokument dokument) => new() { Wurzel = dokument.Wurzel, Vorlagen = [.. dokument.Vorlagen] };

    private static int Zaehlen(Verzeichnis v, Func<Verzeichnis, int> wert) => wert(v) + v.Unterverzeichnisse.Sum(u => Zaehlen(u, wert));
}

/// <summary>Gemeinsames für XML und HTML: verlustfreie Texte und sicheres Einlesen.</summary>
internal static class Xml
{
    public const long MaxZeichen = 100_000_000;
    private const string Kodierung = "kodierung";

    /// <summary>Zeichen, die XML nicht darstellen kann, etwa Steuerzeichen in Passwörtern, werden als Base64 geschrieben.</summary>
    public static void TextSchreiben(XmlWriter w, string text, string vorsatz = "")
    {
        if (IstDarstellbar(text))
        {
            w.WriteString(text);
            return;
        }
        w.WriteAttributeString(vorsatz + Kodierung, "base64");
        w.WriteString(Convert.ToBase64String(MemoryMarshal.AsBytes(text.AsSpan())));
    }

    public static string TextLesen(XElement e, string vorsatz = "")
    {
        if ((string?)e.Attribute(vorsatz + Kodierung) != "base64") return e.Value;
        try
        {
            byte[] bytes = Convert.FromBase64String(e.Value);
            // Ohne Prüfung der Zeichenpaare: Der Text soll genau so zurückkommen, wie er war
            return bytes.Length % 2 == 0 ? new string(MemoryMarshal.Cast<byte, char>(bytes)) : throw Unpassend();
        }
        catch (FormatException) { throw Unpassend(); }
    }

    /// <summary>Für Namen in Attributen. Nicht darstellbare Zeichen sind hier entbehrlich.</summary>
    public static string Bereinigt(string text) => IstDarstellbar(text) ? text : string.Concat(text.Where(z => XmlConvert.IsXmlChar(z)));

    private static bool IstDarstellbar(string text)
    {
        for (int i = 0; i < text.Length; i++)
        {
            if (XmlConvert.IsXmlChar(text[i])) continue;
            if (i + 1 < text.Length && XmlConvert.IsXmlSurrogatePair(text[i + 1], text[i])) i++;
            else return false;
        }
        return true;
    }

    /// <summary>Ohne externe Verweise und ohne Entitäten, damit eine präparierte Datei weder etwas nachlädt noch den Speicher füllt.</summary>
    public static XElement Laden(Stream quelle, bool mitDoctype)
    {
        try
        {
            using var leser = XmlReader.Create(quelle, new XmlReaderSettings
            {
                DtdProcessing = mitDoctype ? DtdProcessing.Ignore : DtdProcessing.Prohibit,
                XmlResolver = null,
                MaxCharactersInDocument = MaxZeichen,
            });
            return XDocument.Load(leser, LoadOptions.PreserveWhitespace).Root!;
        }
        catch (XmlException)
        {
            // Ursache bewusst nicht weitergeben: Sie könnte Teile des Inhalts nennen.
            throw Unpassend();
        }
    }

    public static TresorException Unpassend() =>
        new(T("Der Aufbau der Datei passt nicht. Importieren lassen sich nur unveränderte XML- und HTML-Dateien, die YLKM exportiert hat."));

    public static string Zeit(DateTimeOffset zeit) => zeit.ToString("O", CultureInfo.InvariantCulture);

    public static DateTimeOffset? Zeit(string? text) =>
        DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var zeit) ? zeit : null;

    public static Guid? Kennung(string? text) => Guid.TryParse(text, out var id) ? id : null;

    public static Feldtyp Typ(string? text) => Enum.TryParse(text, out Feldtyp typ) && Enum.IsDefined(typ) ? typ : Feldtyp.Text;

    public static void TiefePruefen(int tiefe)
    {
        if (tiefe > Tresorverwaltung.MaxTiefe) throw new TresorException(T("Die Verzeichnisse in der Datei sind zu tief verschachtelt."));
    }
}
