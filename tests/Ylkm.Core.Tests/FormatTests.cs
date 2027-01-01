using System.Text;
using System.Text.Json;
using Ylkm.Core.Modell;
using Ylkm.Core.Speicherung;

namespace Ylkm.Core.Tests;

public class FormatTests
{
    private Tresorverwaltung _v = null!;

    [SetUp]
    public void NeuerTresor() => _v = new Tresorverwaltung(TresorDokument.Neu());

    private Guid Wurzel => _v.Dokument.Wurzel.Id;

    // ---- Datum ----

    [TestCase("110226", "11.02.2026")]
    [TestCase("11022026", "11.02.2026")]
    [TestCase("20260211", "11.02.2026")]
    [TestCase("1.2.26", "01.02.2026")]
    [TestCase("1.2.2026", "01.02.2026")]
    [TestCase("11 02 26", "11.02.2026")]
    [TestCase("11/02/2026", "11.02.2026")]
    [TestCase("11-02-2026", "11.02.2026")]
    [TestCase("2026-02-11", "11.02.2026")]
    [TestCase("29.02.2028", "29.02.2028")]
    [TestCase("150675", "15.06.1975")]
    public void Datum_wird_ins_Anzeigeformat_gebracht(string eingabe, string erwartet)
    {
        Assert.That(Feldpruefung.Vereinheitlichen(Feldtyp.Datum, eingabe), Is.EqualTo(erwartet));
        Assert.That(Feldpruefung.Pruefen(Feldtyp.Datum, eingabe), Is.Null);
    }

    [TestCase("11226", "5 Ziffern")]
    [TestCase("1122026", "7 Ziffern")]
    [TestCase("123456789", "zu viele")]
    [TestCase("310226", "gibt es nicht")]
    [TestCase("29.02.2026", "gibt es nicht")]
    [TestCase("11.02", "TT.MM.JJJJ")]
    [TestCase("im Mai", "TT.MM.JJJJ")]
    public void Unklares_Datum_bleibt_stehen_und_wird_beanstandet(string eingabe, string hinweis)
    {
        Assert.That(Feldpruefung.Vereinheitlichen(Feldtyp.Datum, eingabe), Is.EqualTo(eingabe));
        Assert.That(Feldpruefung.Pruefen(Feldtyp.Datum, eingabe), Does.Contain(hinweis));
    }

    // ---- BIC ----

    [TestCase("deutdeff", "DEUTDEFF")]
    [TestCase("deut de ff 500", "DEUTDEFF500")]
    [TestCase("BIC: Cobadeffxxx", "COBADEFFXXX")]
    [TestCase("bic/swift: deutdeff", "DEUTDEFF")]
    [TestCase("mein bic", "mein bic")]
    [TestCase("abc", "abc")]
    [TestCase("", "")]
    public void Bic_wird_vereinheitlicht(string eingabe, string erwartet) =>
        Assert.That(Feldpruefung.Vereinheitlichen(Feldtyp.Bic, eingabe), Is.EqualTo(erwartet));

    [TestCase("DEUTDEFF", null)]
    [TestCase("deutdeff500", null)]
    [TestCase(Bic.Beispiel, null)]
    [TestCase("DEUTDEF", "8 oder 11 Stellen, eingegeben sind 7")]
    [TestCase("DEUTDEFF5", "eingegeben sind 9")]
    [TestCase("DEUTXXFF", "ISO 3166-1")]
    [TestCase("DEUT12FF", "Stelle 5 und 6")]
    [TestCase("DEUT*EFF", "nur aus Buchstaben")]
    public void Bic_Hinweise(string eingabe, string? hinweis) =>
        Assert.That(Feldpruefung.Pruefen(Feldtyp.Bic, eingabe), hinweis is null ? Is.Null : Does.Contain(hinweis));

    [Test]
    public void Laenderliste_ist_vollstaendig() => Assert.That(Bic.Laenderzahl, Is.EqualTo(249 + 1)); // dazu XK

    [Test]
    public void Bic_steht_in_der_Datei_so_dass_aeltere_Versionen_sie_lesen_koennen()
    {
        var bank = _v.Dokument.Vorlagen.Single(v => v.Name == "Bankverbindung");
        var konto = _v.SchubladeAnlegen(Wurzel, "Konto", bank);
        _v.Loeschen(_v.SchubladeAnlegen(Wurzel, "Altes Konto", bank).Id);
        _v.FeldHinzufuegen(konto.Id, Feld.Neu("Eigenes", Feldtyp.Bic, "DEUTDEFF"));

        using var puffer = DokumentSerialisierung.Schreiben(_v.Dokument);
        string json = Encoding.UTF8.GetString(puffer.Inhalt).TrimEnd('\0', ' ');
        Assert.That(json, Does.Not.Contain("\"Bic\""));
        Assert.That(json, Does.Contain("BicFelder"));

        var geladen = new Tresorverwaltung(DokumentSerialisierung.Lesen(puffer.Inhalt));
        Assert.That(geladen.SchubladeSuchen(konto.Id)!.Felder.Where(f => f.Typ == Feldtyp.Bic).Select(f => f.Bezeichnung), Is.EqualTo(new[] { "BIC", "Eigenes" }));
        Assert.That(geladen.Dokument.Papierkorb.Single().Schublade!.Felder.Count(f => f.Typ == Feldtyp.Bic), Is.EqualTo(1));
        Assert.That(geladen.Dokument.Vorlagen.Single(v => v.Name == "Bankverbindung").Felder.Count(f => f.Typ == Feldtyp.Bic), Is.EqualTo(1));
        Assert.That(geladen.Dokument.BicFelder, Is.Null);
    }

    [TestCase(false)]
    [TestCase(true)]
    public void Mitgeliefertes_Bic_Feld_aelterer_Tresore_bekommt_den_neuen_Typ(bool selbstGeaendert)
    {
        var bank = _v.Dokument.Vorlagen.Single(v => v.Name == "Bankverbindung");
        var alt = bank with { Felder = [.. bank.Felder.Select(f => f.Typ == Feldtyp.Bic ? f with { Typ = Feldtyp.Text } : f)], GeaendertAm = selbstGeaendert ? DateTimeOffset.UtcNow : null };
        _v.Dokument.Vorlagen[_v.Dokument.Vorlagen.IndexOf(bank)] = alt;
        var konto = _v.SchubladeAnlegen(Wurzel, "Konto", alt);
        konto.Felder.Single(f => f.Bezeichnung == "BIC").Wert = "Fantasie 1";

        using var puffer = DokumentSerialisierung.Schreiben(_v.Dokument);
        var geladen = new Tresorverwaltung(DokumentSerialisierung.Lesen(puffer.Inhalt));
        var feld = geladen.SchubladeSuchen(konto.Id)!.Felder.Single(f => f.Bezeichnung == "BIC");
        Assert.That(feld.Typ, Is.EqualTo(selbstGeaendert ? Feldtyp.Text : Feldtyp.Bic));
        Assert.That(feld.Wert, Is.EqualTo("Fantasie 1"));
    }

    // ---- MAC und IP ----

    [TestCase("fe12z8f9ab86", "FE:12:Z8:F9:AB:86")]
    [TestCase("fe1238f9ab86", "FE:12:38:F9:AB:86")]
    [TestCase("FE-12-38-F9-AB-86", "FE:12:38:F9:AB:86")]
    [TestCase("fe12.38f9.ab86", "FE:12:38:F9:AB:86")]
    [TestCase("fe1238fffef9ab86", "FE:12:38:FF:FE:F9:AB:86")]
    [TestCase("fe-12-38-ff-fe-f9-ab-86", "FE:12:38:FF:FE:F9:AB:86")]
    [TestCase("fe1238f9ab", "fe1238f9ab")]
    [TestCase("", "")]
    public void Mac_bekommt_Doppelpunkte(string eingabe, string erwartet)
    {
        Assert.That(Feldpruefung.Vereinheitlichen(Feldtyp.MacAdresse, eingabe), Is.EqualTo(erwartet));
        Assert.That(Feldpruefung.Vereinheitlichen(Feldtyp.MacAdresse, erwartet), Is.EqualTo(erwartet));
    }

    [TestCase("FE:12:38:F9:AB:86", null)]
    [TestCase("fe1238fffef9ab86", null)]
    [TestCase("FE:12:Z8:F9:AB:86", "„Z“ kommt")]
    [TestCase("FE:12:38:F9:AB", "eingegeben sind 10")]
    [TestCase("FE:12:38:F9:AB:86:12", "eingegeben sind 14")]
    public void Mac_Hinweise(string eingabe, string? hinweis) =>
        Assert.That(Feldpruefung.Pruefen(Feldtyp.MacAdresse, eingabe), hinweis is null ? Is.Null : Does.Contain(hinweis));

    [TestCase("192.168.1.10/24")]
    [TestCase("192.168.1.10 255.255.255.0")]
    [TestCase("192.168.1.10/255.255.255.0")]
    [TestCase("2001:0db8:85a3:0001:0000:0000:0000:0001/64")]
    [TestCase("2001:db8:85a3:1::1/64")]
    public void Ip_bleibt_wie_eingegeben_und_ohne_Hinweis(string eingabe)
    {
        Assert.That(Feldpruefung.Vereinheitlichen(Feldtyp.IpAdresse, eingabe), Is.EqualTo(eingabe));
        Assert.That(Feldpruefung.Pruefen(Feldtyp.IpAdresse, eingabe), Is.Null);
    }

    [Test]
    public void Mac_und_Ip_sind_in_der_Datei_fuer_aeltere_Versionen_lesbar()
    {
        var vorlage = _v.VorlageAnlegen("Netz", [new("IP", Feldtyp.IpAdresse, false), new("MAC", Feldtyp.MacAdresse, false)]);
        var geraet = _v.SchubladeAnlegen(Wurzel, "Drucker", vorlage);
        using var puffer = DokumentSerialisierung.Schreiben(_v.Dokument);
        string json = Encoding.UTF8.GetString(puffer.Inhalt);
        Assert.That(json, Does.Not.Contain("MacAdresse").And.Not.Contain("IpAdresse"));
        var geladen = new Tresorverwaltung(DokumentSerialisierung.Lesen(puffer.Inhalt));
        var erwartet = new[] { Feldtyp.IpAdresse, Feldtyp.MacAdresse };
        Assert.That(geladen.SchubladeSuchen(geraet.Id)!.Felder.Select(f => f.Typ), Is.EqualTo(erwartet));
        Assert.That(geladen.VorlageSuchen(vorlage.Id)!.Felder.Select(f => f.Typ), Is.EqualTo(erwartet));
    }

    // ---- Kartennummer ----

    [TestCase("4111111111111111", "4111 1111 1111 1111")]
    [TestCase("4111-1111-1111-1111", "4111 1111 1111 1111")]
    [TestCase("378282246310005", "3782 822463 10005")]
    [TestCase("30569309025904", "3056 930902 5904")]
    [TestCase("4222222222222", "4222 2222 2222 2")]
    [TestCase("6304000000000000000", "6304 0000 0000 0000 000")]
    [TestCase("1234", "1234")]
    [TestCase("meine Karte", "meine Karte")]
    public void Kartennummer_wird_gruppiert(string eingabe, string erwartet)
    {
        Assert.That(Feldpruefung.Vereinheitlichen(Feldtyp.Kreditkartennummer, eingabe), Is.EqualTo(erwartet));
        Assert.That(Feldpruefung.Vereinheitlichen(Feldtyp.Kreditkartennummer, erwartet), Is.EqualTo(erwartet));
    }

    [TestCase("4111 1111 1111 1111", null)]
    [TestCase("5555555555554444", null)]
    [TestCase("2223003122003222", null)]
    [TestCase("378282246310005", null)]
    [TestCase("4111111111111112", "Prüfziffer")]
    [TestCase("411111111111", "13 bis 19 Stellen, eingegeben sind 12")]
    [TestCase("41111111111111", "13, 16 oder 19 Stellen, eingegeben sind 14")]
    [TestCase("9111111111111111", "Prüfziffer")]
    [TestCase("9111111111111110", "2 bis 6")]
    [TestCase("4111 1111 1111 111x", "nur aus Ziffern")]
    public void Kartennummer_Hinweise(string eingabe, string? hinweis)
    {
        string? text = Feldpruefung.Pruefen(Feldtyp.Kreditkartennummer, eingabe);
        Assert.That(text, hinweis is null ? Is.Null : Does.Contain(hinweis));
    }

    // ---- Gleiche Namen ----

    [Test]
    public void Gleiche_Namen_nur_in_verschiedenen_Verzeichnissen()
    {
        var a = _v.VerzeichnisAnlegen(Wurzel, "A");
        var b = _v.VerzeichnisAnlegen(Wurzel, "B");
        var konto = _v.SchubladeAnlegen(a.Id, "Konto");
        var anderes = _v.SchubladeAnlegen(b.Id, "Konto");
        _v.VerzeichnisAnlegen(a.Id, "Konto"); // Verzeichnis und Tresorschublade dürfen gleich heißen

        Assert.Throws<TresorException>(() => _v.VerzeichnisAnlegen(Wurzel, " a "));
        Assert.That(Assert.Throws<TresorException>(() => _v.SchubladeAnlegen(a.Id, "KONTO"))!.Message, Does.Contain("In „A“").And.Contain("Tresorschublade"));
        Assert.That(Assert.Throws<TresorException>(() => _v.Umbenennen(b.Id, "a"))!.Message, Does.Contain("Auf der obersten Ebene").And.Contain("Verzeichnis"));
        Assert.DoesNotThrow(() => _v.Umbenennen(konto.Id, "konto")); // nur die eigene Schreibweise
        Assert.Throws<TresorException>(() => _v.Verschieben([anderes.Id], a.Id));
        Assert.Throws<TresorException>(() => _v.Verschieben(anderes.Id, a.Id));
        Assert.That(b.Schubladen, Is.EqualTo(new[] { anderes })); // nichts passiert

        var giro = _v.SchubladeAnlegen(a.Id, "Giro");
        Assert.Throws<TresorException>(() => _v.SchubladeAendern(giro.Id, "Konto", [], "", null));
        _v.Umbenennen(anderes.Id, "Konto B");
        _v.Verschieben([anderes.Id], a.Id);
        Assert.That(a.Schubladen.Select(s => s.Name), Is.EqualTo(new[] { "konto", "Giro", "Konto B" }));
    }

    [Test]
    public void Gleichnamige_aus_zwei_Verzeichnissen_passen_nicht_in_ein_drittes()
    {
        var a = _v.VerzeichnisAnlegen(Wurzel, "A");
        var b = _v.VerzeichnisAnlegen(Wurzel, "B");
        var ziel = _v.VerzeichnisAnlegen(Wurzel, "Ziel");
        var x = _v.VerzeichnisAnlegen(a.Id, "X");
        var y = _v.VerzeichnisAnlegen(b.Id, "X");
        Assert.Throws<TresorException>(() => _v.Verschieben([x.Id, y.Id], ziel.Id));
        Assert.That((a.Unterverzeichnisse.Count, b.Unterverzeichnisse.Count, ziel.Unterverzeichnisse.Count), Is.EqualTo((1, 1, 0)));
    }

    [Test]
    public void Vorhandene_gleiche_Namen_bleiben_bedienbar()
    {
        var a = new Tresorschublade { Name = "Doppelt" };
        var b = new Tresorschublade { Name = "Doppelt" };
        _v.Dokument.Wurzel.Schubladen.AddRange([a, b]);
        Assert.DoesNotThrow(() => _v.SchubladeAendern(b.Id, "Doppelt", [], "neu", null));
        Assert.DoesNotThrow(() => _v.Verschieben([b.Id], Wurzel, a.Id));
        Assert.That(_v.Dokument.Wurzel.Schubladen, Is.EqualTo(new[] { b, a }));
    }

    [Test]
    public void Wiederherstellen_und_Import_nummerieren_gleiche_Namen()
    {
        var alt = _v.Loeschen(_v.SchubladeAnlegen(Wurzel, "Konto").Id);
        _v.SchubladeAnlegen(Wurzel, "Konto");
        Assert.That(_v.Wiederherstellen(alt.Id), Is.EqualTo("Konto_01"));

        var quelle = new Verzeichnis { Name = "" };
        quelle.Schubladen.AddRange([new Tresorschublade { Name = "Mail" }, new Tresorschublade { Name = "mail" }, new Tresorschublade { Name = "Konto" }]);
        _v.Importieren(quelle, [], null);
        Assert.That(_v.Dokument.Wurzel.Schubladen.Select(s => s.Name), Is.EqualTo(new[] { "Konto", "Konto_01", "Mail", "mail_01", "Konto_02" }));
    }
}
