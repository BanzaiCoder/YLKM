using System.Text;
using System.Xml;
using System.Xml.Linq;
using Ylkm.Core.Modell;
using static Ylkm.Core.Sprache;

namespace Ylkm.Austausch;

/// <summary>
/// Lesbare und druckbare Übersicht. Die Datei ist zugleich wohlgeformtes XML und lässt sich deshalb wieder einlesen.
/// Gelesen wird der sichtbare Text, es gibt keine versteckte Zweitfassung der Daten.
/// </summary>
public static class HtmlAustausch
{
    private const string Stil = """
        :root{color-scheme:light dark}
        body{font:15px/1.5 "Segoe UI",system-ui,sans-serif;max-width:900px;margin:2rem auto;padding:0 1rem}
        h1{margin-bottom:0}h2,h3,h4,h5,h6{margin:1.5rem 0 .5rem}
        header p{color:#b3261e}section section{margin-left:1.25rem}
        section[data-art=verzeichnis]{border-left:3px solid #0f6cbd;padding-left:1rem;margin-top:1.5rem}
        article{border:1px solid #8885;border-radius:4px;padding:.25rem 1rem .75rem;margin:1rem 0;break-inside:avoid}
        article h2,article h3,article h4,article h5,article h6{font-size:1.05rem;margin:.5rem 0}
        table{border-collapse:collapse;width:100%}th,td{text-align:left;vertical-align:top;padding:.25rem .5rem;border-top:1px solid #8883}
        th{width:14rem;font-weight:400;opacity:.75}td,[data-art=notizen]{white-space:pre-wrap;overflow-wrap:anywhere}
        [data-sensibel=true] td{font-family:Consolas,monospace}[data-art=notizen]{margin:.5rem}
        """;

    public static void Schreiben(Stream ziel, Austauschdaten daten, string titel, string programm)
    {
        using var w = XmlWriter.Create(ziel, new XmlWriterSettings
        {
            OmitXmlDeclaration = true, NewLineHandling = NewLineHandling.Entitize, Encoding = new UTF8Encoding(false),
        });
        w.WriteRaw("<!DOCTYPE html>\n");
        w.WriteStartElement("html");
        w.WriteAttributeString("lang", Kuerzel);
        w.WriteAttributeString("data-ylkm", "1");
        w.WriteStartElement("head");
        w.WriteStartElement("meta");
        w.WriteAttributeString("charset", "utf-8");
        w.WriteEndElement();
        Element("title", titel);
        Element("style", Stil);
        w.WriteEndElement();
        w.WriteString("\n");
        w.WriteStartElement("body");
        w.WriteStartElement("header");
        Element("h1", titel);
        Element("p", F($"Exportiert mit {programm} am {DateTime.Now:dd.MM.yyyy, HH:mm} Uhr. Diese Datei ist nicht verschlüsselt und zeigt alle Passwörter offen."));
        w.WriteEndElement();
        w.WriteString("\n");
        w.WriteStartElement("main");
        Inhalt(daten.Wurzel, 2);
        w.WriteFullEndElement();

        w.WriteStartElement("section");
        w.WriteAttributeString("data-art", "vorlagen");
        Element("h2", T("Vorlagen"));
        foreach (var v in daten.Vorlagen)
        {
            w.WriteStartElement("article");
            w.WriteAttributeString("data-art", "vorlage");
            w.WriteAttributeString("data-id", v.Id.ToString());
            if (v.GeaendertAm is { } zeit) w.WriteAttributeString("data-geaendert", Xml.Zeit(zeit));
            Element("h3", v.Name);
            w.WriteStartElement("table");
            foreach (var f in v.Felder) Zeile(f.Bezeichnung, f.Typ, f.Sensibel, "data-id", f.Id, f.Typ.Anzeigename());
            w.WriteFullEndElement();
            w.WriteEndElement();
            w.WriteString("\n");
        }
        w.WriteFullEndElement();
        w.WriteEndElement();
        w.WriteEndElement();

        void Element(string name, string text)
        {
            w.WriteStartElement(name);
            Xml.TextSchreiben(w, text, "data-");
            w.WriteFullEndElement();
        }

        void Zeile(string bezeichnung, Feldtyp typ, bool sensibel, string kennungsname, Guid? kennung, string wert)
        {
            w.WriteStartElement("tr");
            w.WriteAttributeString("data-typ", typ.ToString());
            w.WriteAttributeString("data-sensibel", XmlConvert.ToString(sensibel));
            if (kennung is { } id) w.WriteAttributeString(kennungsname, id.ToString());
            Element("th", bezeichnung);
            Element("td", wert);
            w.WriteEndElement();
        }

        void Inhalt(Verzeichnis verzeichnis, int ebene)
        {
            string ueberschrift = "h" + Math.Min(ebene, 6);
            foreach (var s in verzeichnis.Schubladen)
            {
                w.WriteStartElement("article");
                w.WriteAttributeString("data-art", "schublade");
                if (s.VorlageId is { } vorlage) w.WriteAttributeString("data-vorlage", vorlage.ToString());
                if (s.IstFavorit) w.WriteAttributeString("data-favorit", "true");
                w.WriteAttributeString("data-erstellt", Xml.Zeit(s.ErstelltAm));
                w.WriteAttributeString("data-geaendert", Xml.Zeit(s.GeaendertAm));
                Element(ueberschrift, s.Name);
                if (s.Felder.Count > 0)
                {
                    w.WriteStartElement("table");
                    foreach (var f in s.Felder) Zeile(f.Bezeichnung, f.Typ, f.Sensibel, "data-vorlagenfeld", f.VorlagenFeldId, f.Wert);
                    w.WriteEndElement();
                }
                if (s.Notizen.Length > 0)
                {
                    w.WriteStartElement("div");
                    w.WriteAttributeString("data-art", "notizen");
                    Xml.TextSchreiben(w, s.Notizen, "data-");
                    w.WriteFullEndElement();
                }
                w.WriteEndElement();
                w.WriteString("\n");
            }
            foreach (var u in verzeichnis.Unterverzeichnisse)
            {
                w.WriteStartElement("section");
                w.WriteAttributeString("data-art", "verzeichnis");
                Element(ueberschrift, u.Name);
                Inhalt(u, ebene + 1);
                w.WriteEndElement();
                w.WriteString("\n");
            }
        }
    }

    public static Austauschdaten Lesen(Stream quelle)
    {
        var wurzel = Xml.Laden(quelle, mitDoctype: true);
        if (wurzel.Name != "html" || (string?)wurzel.Attribute("data-ylkm") != "1" || wurzel.Element("body")?.Element("main") is not { } main)
            throw Xml.Unpassend();

        var daten = new Austauschdaten();
        foreach (var v in Mit(wurzel.Element("body")!.Elements("section").SelectMany(s => s.Elements()), "vorlage"))
            daten.Vorlagen.Add(new Vorlage(Ueberschrift(v), [.. Zeilen(v).Select(z =>
                new VorlagenFeld(Text(z, "th"), Typ(z), Sensibel(z)) { Id = Xml.Kennung((string?)z.Attribute("data-id")) ?? Guid.NewGuid() })])
            {
                Id = Xml.Kennung((string?)v.Attribute("data-id")) ?? Guid.NewGuid(),
                GeaendertAm = Xml.Zeit((string?)v.Attribute("data-geaendert")),
            });
        InhaltLesen(main, daten.Wurzel, 1);
        return daten;

        static IEnumerable<XElement> Mit(IEnumerable<XElement> liste, string art) => liste.Where(e => (string?)e.Attribute("data-art") == art);
        static IEnumerable<XElement> Zeilen(XElement e) => e.Elements("table").Elements("tr");
        static string Text(XElement e, string name) => e.Element(name) is { } t ? Xml.TextLesen(t, "data-") : "";
        static string Ueberschrift(XElement e) =>
            e.Elements().FirstOrDefault(k => k.Name.LocalName is ['h', >= '1' and <= '6']) is { } h ? Xml.TextLesen(h, "data-") : "";
        static Feldtyp Typ(XElement z) => Xml.Typ((string?)z.Attribute("data-typ"));
        static bool Sensibel(XElement z) => (string?)z.Attribute("data-sensibel") is not "false";

        static void InhaltLesen(XElement e, Verzeichnis ziel, int tiefe)
        {
            Xml.TiefePruefen(tiefe);
            foreach (var s in Mit(e.Elements(), "schublade"))
                ziel.Schubladen.Add(new Tresorschublade
                {
                    Name = Ueberschrift(s),
                    VorlageId = Xml.Kennung((string?)s.Attribute("data-vorlage")),
                    IstFavorit = (string?)s.Attribute("data-favorit") == "true",
                    ErstelltAm = Xml.Zeit((string?)s.Attribute("data-erstellt")) ?? DateTimeOffset.UtcNow,
                    GeaendertAm = Xml.Zeit((string?)s.Attribute("data-geaendert")) ?? DateTimeOffset.UtcNow,
                    Notizen = Mit(s.Elements(), "notizen").FirstOrDefault() is { } n ? Xml.TextLesen(n, "data-") : "",
                    Felder = [.. Zeilen(s).Select(z => new Feld
                    {
                        Bezeichnung = Text(z, "th"), Typ = Typ(z), Sensibel = Sensibel(z), Wert = Text(z, "td"),
                        VorlagenFeldId = Xml.Kennung((string?)z.Attribute("data-vorlagenfeld")),
                    })],
                });
            foreach (var u in Mit(e.Elements(), "verzeichnis"))
            {
                var neu = new Verzeichnis { Name = Ueberschrift(u) };
                ziel.Unterverzeichnisse.Add(neu);
                InhaltLesen(u, neu, tiefe + 1);
            }
        }
    }
}
