global using NUnit.Framework;
using System.Text;
using Ylkm.Core;
using Ylkm.Core.Modell;

namespace Ylkm.Austausch.Tests;

public class AustauschTests
{
    private const string Schwierig = "=1+1;\"a\",<b>&amp;\r\n\tZeile 2\n  Ende  ü€😀";

    private static Tresorverwaltung Beispiel()
    {
        var v = new Tresorverwaltung(TresorDokument.Neu());
        var banken = v.VerzeichnisAnlegen(v.Dokument.Wurzel.Id, "Banken & <Co>");
        var privat = v.VerzeichnisAnlegen(banken.Id, "Privat");
        var giro = v.SchubladeAnlegen(privat.Id, "Giro \"Haupt\"", v.Dokument.Vorlagen[1]);
        giro.Felder.Single(f => f.Bezeichnung == "Bank").Wert = "Sparkasse";
        giro.Felder.Single(f => f.Bezeichnung == "PIN").Wert = "0012";
        giro.Felder.Add(new Feld { Bezeichnung = "PIN", Typ = Feldtyp.Pin, Sensibel = true, Wert = "zweite" });
        giro.Felder.Add(new Feld { Bezeichnung = "Verzeichnis", Typ = Feldtyp.Text, Wert = "x" });
        giro.IstFavorit = true;
        giro.Notizen = "Berater\r\nMüller";
        var login = v.SchubladeAnlegen(v.Dokument.Wurzel.Id, "Shop", v.Dokument.Vorlagen[0]);
        login.Felder[3].Wert = Schwierig;
        login.Felder.Add(new Feld { Bezeichnung = "Steuerzeichen", Typ = Feldtyp.Passwort, Sensibel = true, Wert = "a\u0001b\uD800" });
        login.Felder.Add(new Feld { Bezeichnung = "Leerraum", Typ = Feldtyp.Text, Wert = "   " });
        v.SchubladeAnlegen(v.Dokument.Wurzel.Id, "Leer");
        return v;
    }

    private static string Text(Verzeichnis v) => $"{v.Name}[{string.Join("|", v.Unterverzeichnisse.Select(Text))}][{string.Join("|", v.Schubladen.Select(s =>
        $"{s.Name}/{s.VorlageId}/{s.IstFavorit}/{s.Notizen}/{s.GeaendertAm:O}/{string.Join(",", s.Felder.Select(f => $"{f.Bezeichnung}:{f.Typ}:{f.Sensibel}:{f.VorlagenFeldId}={f.Wert}"))}"))}]";

    private static byte[] Datei(Action<Stream> schreiben)
    {
        var s = new MemoryStream();
        schreiben(s);
        return s.ToArray();
    }

    [Test]
    public void Xml_und_Html_erhalten_alles([Values] bool html)
    {
        var v = Beispiel();
        byte[] datei = Datei(s =>
        {
            if (html) HtmlAustausch.Schreiben(s, Austauschdaten.Aus(v.Dokument), "Tresor <A>", "YLKM");
            else XmlAustausch.Schreiben(s, Austauschdaten.Aus(v.Dokument), "YLKM");
        });
        var gelesen = html ? HtmlAustausch.Lesen(new MemoryStream(datei)) : XmlAustausch.Lesen(new MemoryStream(datei));
        Assert.That(Text(gelesen.Wurzel), Is.EqualTo(Text(v.Dokument.Wurzel)));
        Assert.That(gelesen.Vorlagen.Select(x => (x.Id, x.Name)), Is.EqualTo(v.Dokument.Vorlagen.Select(x => (x.Id, x.Name))));
        Assert.That(gelesen.Vorlagen.SelectMany(x => x.Felder), Is.EqualTo(v.Dokument.Vorlagen.SelectMany(x => x.Felder)));
        Assert.That((gelesen.AnzahlSchubladen, gelesen.AnzahlVerzeichnisse), Is.EqualTo((3, 2)));

        var ziel = new Tresorverwaltung(TresorDokument.Neu());
        ziel.Importieren(gelesen.Wurzel, gelesen.Vorlagen, null);
        Assert.That(Text(ziel.Dokument.Wurzel), Is.EqualTo(Text(v.Dokument.Wurzel)));
        Assert.That(ziel.Dokument.Vorlagen, Has.Count.EqualTo(3));
    }

    [Test]
    public void Html_enthaelt_jeden_Wert_nur_einmal()
    {
        var v = new Tresorverwaltung(TresorDokument.Neu());
        v.SchubladeAnlegen(v.Dokument.Wurzel.Id, "Einmalig", v.Dokument.Vorlagen[0]).Felder[3].Wert = "geheim4711";
        string html = Encoding.UTF8.GetString(Datei(s => HtmlAustausch.Schreiben(s, Austauschdaten.Aus(v.Dokument), "T", "YLKM")));
        Assert.That(html.Split("geheim4711"), Has.Length.EqualTo(2));
        Assert.That(html.Split("Einmalig"), Has.Length.EqualTo(2));
        Assert.That(html, Does.StartWith("<!DOCTYPE html>").And.Contain("<td></td>"));
    }

    [Test]
    public void Eigene_Csv_laesst_sich_wieder_einlesen()
    {
        var v = Beispiel();
        var shop = v.Dokument.Wurzel.Schubladen[0];
        shop.Felder.RemoveAll(f => f.Bezeichnung is "Steuerzeichen" or "Leerraum");
        byte[] datei = Datei(s => CsvAustausch.Schreiben(s, Austauschdaten.Aus(v.Dokument)));
        var tabelle = CsvAustausch.Lesen(datei);
        Assert.That(tabelle.Kopf, Is.EqualTo(new[] { "Verzeichnis", "Tresorschublade", "Vorlage", "Webadresse", "Benutzername", "E-Mail", "Passwort",
            "Bank", "Kontoinhaber", "IBAN", "BIC", "Online-Banking", "Zugangsnummer", "PIN", "Telefon Sperrung", "PIN (2)", "Verzeichnis (2)", "Notizen" }));

        var daten = CsvAustausch.Umsetzen(tabelle, CsvAustausch.Vorschlagen(tabelle, v.Dokument.Vorlagen), v.Dokument.Vorlagen, null);
        var giro = daten.Wurzel.Unterverzeichnisse.Single().Unterverzeichnisse.Single().Schubladen.Single();
        Assert.That((giro.Name, giro.Notizen, giro.VorlageId), Is.EqualTo(("Giro \"Haupt\"", "Berater\r\nMüller", (Guid?)v.Dokument.Vorlagen[1].Id)));
        Assert.That(giro.Felder.Where(f => f.Wert.Length > 0).Select(f => (f.Bezeichnung, f.Wert, f.Sensibel)),
            Is.EqualTo(new[] { ("Bank", "Sparkasse", false), ("PIN", "0012", true), ("PIN (2)", "zweite", true), ("Verzeichnis (2)", "x", false) }));
        Assert.That(daten.Wurzel.Schubladen.Select(s => s.Name), Is.EqualTo(new[] { "Shop", "Leer" }));
        Assert.That(daten.Wurzel.Schubladen[0].Felder[3].Wert, Is.EqualTo(Schwierig));
    }

    private static Austauschdaten Fremd(string csv, Vorlage? standard = null, Encoding? kodierung = null)
    {
        var t = CsvAustausch.Lesen((kodierung ?? Encoding.UTF8).GetBytes(csv));
        return CsvAustausch.Umsetzen(t, CsvAustausch.Vorschlagen(t, Vorlage.Mitgeliefert), Vorlage.Mitgeliefert, standard);
    }

    [Test]
    public void KeePassXC()
    {
        var d = Fremd("""
            "Group","Title","Username","Password","URL","Notes","TOTP","Icon","Last Modified","Created"
            "Root/Internet/Mail","Post","max","a,""b;c","https://post.example","Zeile 1
            Zeile 2","","0","2026-01-01T00:00:00Z","2026-01-01T00:00:00Z"
            "Root","Router","admin","x","","","","0","",""
            """, Vorlage.Mitgeliefert[0]);
        var post = d.Wurzel.Unterverzeichnisse.Single(v => v.Name == "Internet").Unterverzeichnisse.Single(v => v.Name == "Mail").Schubladen.Single();
        Assert.That(post.Felder.Select(f => (f.Bezeichnung, f.Wert)), Is.EqualTo(new[] { ("Webadresse", "https://post.example"), ("Benutzername", "max"), ("E-Mail", ""), ("Passwort", "a,\"b;c") }));
        Assert.That(post.Felder[3].Sensibel, Is.True);
        Assert.That(post.Notizen, Does.StartWith("Zeile 1").And.EndWith("Zeile 2"));
        Assert.That(d.Wurzel.Schubladen.Single().Name, Is.EqualTo("Router"));
    }

    [Test]
    public void Bitwarden_Firefox_und_Windows_1252()
    {
        var b = Fremd("folder,favorite,type,name,notes,fields,reprompt,login_uri,login_username,login_password,login_totp\nArbeit,,login,Git,,,0,git.example,ich,pw,\n");
        Assert.That(b.Wurzel.Unterverzeichnisse.Single().Schubladen.Single().Felder.Select(f => (f.Bezeichnung, f.Wert)),
            Is.EqualTo(new[] { ("Webadresse", "https://git.example"), ("Benutzername", "ich"), ("Passwort", "pw") }));
        var f = Fremd("\"url\",\"username\",\"password\",\"httpRealm\",\"formActionOrigin\",\"guid\"\n\"https://a.example/x\",\"u\",\"p\",\"\",\"\",\"{1}\"");
        Assert.That(f.Wurzel.Schubladen.Single().Name, Is.EqualTo("a.example"));
        Assert.That(f.Wurzel.Schubladen.Single().Felder, Has.Count.EqualTo(3));
        var w = Fremd("Name;Kennwort;Kundennr\nMüller;pässwort;7", kodierung: Encoding.Latin1);
        Assert.That(w.Wurzel.Schubladen.Single().Name, Is.EqualTo("Müller"));
        Assert.That(w.Wurzel.Schubladen.Single().Felder.Select(x => (x.Bezeichnung, x.Wert)), Is.EqualTo(new[] { ("Passwort", "pässwort"), ("Kundennr", "7") }));
    }

    [TestCase("passwort\ngeheim1\ngeheim2", "nur eine Spalte")]
    [TestCase("Name;Passwort", "nur Überschriften")]
    [TestCase("Name;Passwort\nA;b;c;d\nB;c", "4 statt 2")]
    [TestCase("", "leer")]
    [TestCase("\"Name;offen\nA;b", "keine gültige")]
    public void Unpassende_Csv_wird_abgelehnt(string csv, string meldung)
    {
        var fehler = Assert.Throws<TresorException>(() => CsvAustausch.Lesen(Encoding.UTF8.GetBytes(csv)));
        Assert.That(fehler!.Message, Does.Contain(meldung).And.Not.Contain("geheim"));
    }

    [TestCase("<KeePassFile><Root/></KeePassFile>")]
    [TestCase("<YlkmExport version=\"1\"><Inhalt>")]
    [TestCase("<!DOCTYPE x [<!ENTITY a \"aaaa\">]><YlkmExport version=\"1\"><Inhalt/></YlkmExport>")]
    [TestCase("<!DOCTYPE html><html><body><p>geheim<br></body></html>")]
    [TestCase("<!DOCTYPE html><html><body><main/></body></html>")]
    public void Fremde_Xml_und_Html_werden_abgelehnt(string text)
    {
        string pfad = Path.GetTempFileName();
        try
        {
            File.WriteAllText(pfad, text);
            Assert.That(Assert.Throws<TresorException>(() => Importdatei.Lesen(pfad))!.Message, Does.Contain("passt nicht").And.Not.Contain("geheim"));
        }
        finally { File.Delete(pfad); }
    }

    [Test]
    public void Neuere_Version_und_zu_tiefe_Verschachtelung()
    {
        static TresorException Fehler(string xml) => Assert.Throws<TresorException>(() => XmlAustausch.Lesen(new MemoryStream(Encoding.UTF8.GetBytes(xml))))!;
        Assert.That(Fehler("<YlkmExport version=\"9\"><Inhalt/></YlkmExport>").Message, Does.Contain("neueren Version"));
        string tief = string.Concat(Enumerable.Repeat("<Verzeichnis name=\"x\">", 150)) + string.Concat(Enumerable.Repeat("</Verzeichnis>", 150));
        Assert.That(Fehler($"<YlkmExport version=\"1\"><Inhalt>{tief}</Inhalt></YlkmExport>").Message, Does.Contain("zu tief"));
    }

    [Test]
    public void Import_in_vorhandenen_Tresor_aendert_nichts_Vorhandenes()
    {
        var ziel = Beispiel();
        string vorher = Text(ziel.Dokument.Wurzel.Unterverzeichnisse[0]);
        ziel.VorlageAendern(ziel.Dokument.Vorlagen[0].Id, "Account-Login", [.. ziel.Dokument.Vorlagen[0].Felder, new VorlagenFeld("Kunde", Feldtyp.Text, false)]);

        var fremd = Vorlage.Mitgeliefert[0].Kopie("Account-Login"); // gleicher Name, andere Kennungen
        var neu = new Vorlage("WLAN", [new VorlagenFeld("Schlüssel", Feldtyp.Passwort, true)]);
        var quelle = new Verzeichnis { Name = "" };
        quelle.Schubladen.Add(new Tresorschublade { Name = " ", Felder = fremd.FelderErzeugen(true), VorlageId = fremd.Id });
        quelle.Schubladen.Add(new Tresorschublade { Name = new string('x', 300), Felder = neu.FelderErzeugen(true), VorlageId = neu.Id });
        ziel.Importieren(quelle, [fremd, neu], "Import");

        Assert.That(Text(ziel.Dokument.Wurzel.Unterverzeichnisse[0]), Is.EqualTo(vorher));
        var import = ziel.Dokument.Wurzel.Unterverzeichnisse[1];
        Assert.That((import.Name, import.Schubladen[0].Name, import.Schubladen[1].Name.Length), Is.EqualTo(("Import", "Ohne Namen", 200)));
        Assert.That(import.Schubladen[0].VorlageId, Is.EqualTo(ziel.Dokument.Vorlagen[0].Id));
        Assert.That(import.Schubladen[0].Felder.Select(f => f.VorlagenFeldId), Is.EqualTo(ziel.Dokument.Vorlagen[0].Felder.Take(4).Select(f => (Guid?)f.Id)));
        Assert.That(ziel.Dokument.Vorlagen.Select(v => v.Name), Is.EqualTo(new[] { "Account-Login", "Bankverbindung", "Kreditkarte", "WLAN" }));
    }

    [Test]
    public void Formeln_in_der_CSV_Datei_sind_entschaerft_und_kommen_unveraendert_zurueck()
    {
        string[] werte = ["=HYPERLINK(\"http://x\")", "'=cmd|' /C calc'!A0", "@SUM(1)", "+49 170 123", "-abc=", "=abc", "''+a(b", "'normal"];
        var daten = new Austauschdaten();
        daten.Wurzel.Schubladen.Add(new Tresorschublade { Name = "S", Felder = [.. werte.Select((w, i) => Feld.Neu("F" + i, Feldtyp.Text, w))] });
        var ziel = new MemoryStream();
        CsvAustausch.Schreiben(ziel, daten);
        string text = System.Text.Encoding.UTF8.GetString(ziel.ToArray());
        Assert.That(text, Does.Contain("\"'=HYPERLINK").Or.Contain("'=HYPERLINK"));
        Assert.That(text, Does.Contain(";+49 170 123;-abc=;=abc;"), "Harmloses bleibt, wie es ist");
        var t = CsvAustausch.Lesen(ziel.ToArray());
        var zurueck = CsvAustausch.Umsetzen(t, CsvAustausch.Vorschlagen(t, []), [], null);
        Assert.That(zurueck.Wurzel.Schubladen.Single().Felder.Select(f => f.Wert), Is.EqualTo(werte));
    }

    [Test]
    public void Viele_Zeilen_und_UTF16()
    {
        string csv = "Name;Passwort\n" + string.Concat(Enumerable.Range(0, 1000).Select(i => $"E{i};\"p,{i}\"\n"));
        Assert.That(Importdatei.Lesen(new MemoryStream(System.Text.Encoding.UTF8.GetBytes(csv)), "a.csv").Tabelle!.Zeilen, Has.Count.EqualTo(1000));
        var xml = new MemoryStream();
        var daten = new Austauschdaten();
        daten.Wurzel.Schubladen.Add(new Tresorschublade { Name = "Ä" });
        XmlAustausch.Schreiben(xml, daten, "Test");
        string text = System.Text.Encoding.UTF8.GetString(xml.ToArray()).TrimStart('\uFEFF').Replace("utf-8", "utf-16");
        foreach (var kodierung in new System.Text.Encoding[] { System.Text.Encoding.Unicode, System.Text.Encoding.BigEndianUnicode })
            Assert.That(Importdatei.Lesen(new MemoryStream([.. kodierung.GetPreamble(), .. kodierung.GetBytes(text)]), "a.xml").Daten!.Wurzel.Schubladen.Single().Name, Is.EqualTo("Ä"));
    }
}
