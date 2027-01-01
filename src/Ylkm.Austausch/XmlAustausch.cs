using System.Xml;
using System.Xml.Linq;
using Ylkm.Core;
using Ylkm.Core.Modell;
using static Ylkm.Core.Sprache;

namespace Ylkm.Austausch;

/// <summary>Vollständiges Format: Verzeichnisse, Feldtypen, Vorlagen und deren Zuordnung bleiben erhalten.</summary>
public static class XmlAustausch
{
    public const string Wurzelname = "YlkmExport";
    private const int Version = 1;

    public static void Schreiben(Stream ziel, Austauschdaten daten, string programm)
    {
        using var w = XmlWriter.Create(ziel, new XmlWriterSettings { Indent = true, NewLineHandling = NewLineHandling.Entitize, NewLineChars = "\r\n" });
        w.WriteStartElement(Wurzelname);
        w.WriteAttributeString("version", XmlConvert.ToString(Version));
        w.WriteAttributeString("programm", programm);
        w.WriteAttributeString("erstellt", Xml.Zeit(DateTimeOffset.Now));

        w.WriteStartElement("Vorlagen");
        foreach (var v in daten.Vorlagen)
        {
            w.WriteStartElement("Vorlage");
            w.WriteAttributeString("id", v.Id.ToString());
            w.WriteAttributeString("name", Xml.Bereinigt(v.Name));
            if (v.GeaendertAm is { } zeit) w.WriteAttributeString("geaendert", Xml.Zeit(zeit));
            foreach (var f in v.Felder)
            {
                w.WriteStartElement("Vorlagenfeld");
                w.WriteAttributeString("id", f.Id.ToString());
                Feldkopf(f.Bezeichnung, f.Typ, f.Sensibel);
                w.WriteEndElement();
            }
            w.WriteEndElement();
        }
        w.WriteEndElement();

        w.WriteStartElement("Inhalt");
        InhaltSchreiben(daten.Wurzel);
        w.WriteEndElement();
        w.WriteEndElement();

        void Feldkopf(string bezeichnung, Feldtyp typ, bool sensibel)
        {
            w.WriteAttributeString("name", Xml.Bereinigt(bezeichnung));
            w.WriteAttributeString("typ", typ.ToString());
            w.WriteAttributeString("sensibel", XmlConvert.ToString(sensibel));
        }

        void InhaltSchreiben(Verzeichnis verzeichnis)
        {
            foreach (var u in verzeichnis.Unterverzeichnisse)
            {
                w.WriteStartElement("Verzeichnis");
                w.WriteAttributeString("name", Xml.Bereinigt(u.Name));
                InhaltSchreiben(u);
                w.WriteEndElement();
            }
            foreach (var s in verzeichnis.Schubladen)
            {
                w.WriteStartElement("Tresorschublade");
                w.WriteAttributeString("name", Xml.Bereinigt(s.Name));
                if (s.VorlageId is { } vorlage) w.WriteAttributeString("vorlage", vorlage.ToString());
                if (s.IstFavorit) w.WriteAttributeString("favorit", "true");
                w.WriteAttributeString("erstellt", Xml.Zeit(s.ErstelltAm));
                w.WriteAttributeString("geaendert", Xml.Zeit(s.GeaendertAm));
                foreach (var f in s.Felder)
                {
                    w.WriteStartElement("Feld");
                    Feldkopf(f.Bezeichnung, f.Typ, f.Sensibel);
                    if (f.VorlagenFeldId is { } id) w.WriteAttributeString("vorlagenfeld", id.ToString());
                    Xml.TextSchreiben(w, f.Wert);
                    w.WriteEndElement();
                }
                if (s.Notizen.Length > 0)
                {
                    w.WriteStartElement("Notizen");
                    Xml.TextSchreiben(w, s.Notizen);
                    w.WriteEndElement();
                }
                w.WriteEndElement();
            }
        }
    }

    public static Austauschdaten Lesen(Stream quelle)
    {
        var wurzel = Xml.Laden(quelle, mitDoctype: false);
        if (wurzel.Name != Wurzelname || wurzel.Element("Inhalt") is not { } inhalt) throw Xml.Unpassend();
        if (!int.TryParse((string?)wurzel.Attribute("version"), out int version)) throw Xml.Unpassend();
        if (version > Version) throw new TresorException(T("Die Datei stammt aus einer neueren Version von YLKM."));

        var daten = new Austauschdaten();
        foreach (var v in wurzel.Element("Vorlagen")?.Elements("Vorlage") ?? [])
            daten.Vorlagen.Add(new Vorlage(Name(v), [.. v.Elements("Vorlagenfeld").Select(f =>
                new VorlagenFeld(Name(f), Xml.Typ((string?)f.Attribute("typ")), Sensibel(f)) { Id = Xml.Kennung((string?)f.Attribute("id")) ?? Guid.NewGuid() })])
            {
                Id = Xml.Kennung((string?)v.Attribute("id")) ?? Guid.NewGuid(),
                GeaendertAm = Xml.Zeit((string?)v.Attribute("geaendert")),
            });
        InhaltLesen(inhalt, daten.Wurzel, 1);
        return daten;

        static string Name(XElement e) => (string?)e.Attribute("name") ?? "";
        static bool Sensibel(XElement e) => (string?)e.Attribute("sensibel") is not "false"; // im Zweifel verdeckt

        static void InhaltLesen(XElement e, Verzeichnis ziel, int tiefe)
        {
            Xml.TiefePruefen(tiefe);
            foreach (var u in e.Elements("Verzeichnis"))
            {
                var neu = new Verzeichnis { Name = Name(u) };
                ziel.Unterverzeichnisse.Add(neu);
                InhaltLesen(u, neu, tiefe + 1);
            }
            foreach (var s in e.Elements("Tresorschublade"))
                ziel.Schubladen.Add(new Tresorschublade
                {
                    Name = Name(s),
                    VorlageId = Xml.Kennung((string?)s.Attribute("vorlage")),
                    IstFavorit = (string?)s.Attribute("favorit") == "true",
                    ErstelltAm = Xml.Zeit((string?)s.Attribute("erstellt")) ?? DateTimeOffset.UtcNow,
                    GeaendertAm = Xml.Zeit((string?)s.Attribute("geaendert")) ?? DateTimeOffset.UtcNow,
                    Notizen = s.Element("Notizen") is { } n ? Xml.TextLesen(n) : "",
                    Felder = [.. s.Elements("Feld").Select(f => new Feld
                    {
                        Bezeichnung = Name(f), Typ = Xml.Typ((string?)f.Attribute("typ")), Sensibel = Sensibel(f), Wert = Xml.TextLesen(f),
                        VorlagenFeldId = Xml.Kennung((string?)f.Attribute("vorlagenfeld")),
                    })],
                });
        }
    }
}
