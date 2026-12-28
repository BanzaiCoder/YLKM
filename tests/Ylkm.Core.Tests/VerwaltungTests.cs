using Ylkm.Core.Modell;

namespace Ylkm.Core.Tests;

public class VerwaltungTests : TresorTest
{
    private Tresorverwaltung _v = null!;
    private Guid Wurzel => _v.Dokument.Wurzel.Id;

    [SetUp]
    public void Neu() => _v = new Tresorverwaltung(new TresorDokument());

    [Test]
    public void Verschieben_innerhalb_und_zwischen_Verzeichnissen()
    {
        var a = _v.VerzeichnisAnlegen(Wurzel, "A");
        var b = _v.VerzeichnisAnlegen(Wurzel, "B");
        var s = _v.SchubladeAnlegen(a.Id, "S");
        _v.Verschieben(s.Id, b.Id);
        _v.Verschieben(b.Id, Wurzel, 0);
        Assert.That(a.Schubladen, Is.Empty);
        Assert.That(b.Schubladen.Single(), Is.SameAs(s));
        Assert.That(_v.Dokument.Wurzel.Unterverzeichnisse, Is.EqualTo(new[] { b, a }));
    }

    [Test]
    public void Verzeichnis_kann_nicht_in_sich_selbst_verschoben_werden()
    {
        var a = _v.VerzeichnisAnlegen(Wurzel, "A");
        var kind = _v.VerzeichnisAnlegen(a.Id, "Kind");
        Assert.Throws<TresorException>(() => _v.Verschieben(a.Id, kind.Id));
        Assert.Throws<TresorException>(() => _v.Verschieben(a.Id, a.Id));
        Assert.That(_v.VerzeichnisSuchen(kind.Id), Is.Not.Null);
    }

    [Test]
    public void Loeschen_und_Wiederherstellen()
    {
        var a = _v.VerzeichnisAnlegen(Wurzel, "A");
        var s = _v.SchubladeAnlegen(a.Id, "S");
        var geloeschteSchublade = _v.Loeschen(s.Id);
        var geloeschtesVerzeichnis = _v.Loeschen(a.Id);
        Assert.That(_v.Dokument.Wurzel.Unterverzeichnisse, Is.Empty);

        _v.Wiederherstellen(geloeschteSchublade.Id); // A ist noch im Papierkorb
        Assert.That(_v.Dokument.Wurzel.Schubladen.Single(), Is.SameAs(s));
        _v.Wiederherstellen(geloeschtesVerzeichnis.Id);
        Assert.That(_v.Dokument.Wurzel.Unterverzeichnisse.Single(), Is.SameAs(a));
        Assert.That(_v.Dokument.Papierkorb, Is.Empty);
    }

    [Test]
    public void Oberste_Ebene_ist_geschuetzt()
    {
        var a = _v.VerzeichnisAnlegen(Wurzel, "A");
        Assert.Throws<TresorException>(() => _v.Loeschen(Wurzel));
        Assert.Throws<TresorException>(() => _v.Umbenennen(Wurzel, "X"));
        Assert.Throws<TresorException>(() => _v.Verschieben(Wurzel, a.Id));
    }

    [Test]
    public void Groesste_erlaubte_Tiefe_laesst_sich_speichern_und_laden()
    {
        using (var tresor = NeuerTresor())
        {
            var v = tresor.Verwaltung;
            Guid ort = v.Dokument.Wurzel.Id;
            Guid oberstes = Guid.Empty;
            for (int i = 0; i < Tresorverwaltung.MaxTiefe; i++)
            {
                ort = v.VerzeichnisAnlegen(ort, $"Ebene {i + 1}").Id;
                if (i == 0) oberstes = ort;
            }
            v.SchubladeAnlegen(ort, "Ganz unten", Vorlage.Mitgeliefert[0]);
            Assert.Throws<TresorException>(() => v.VerzeichnisAnlegen(ort, "zu tief"));

            var daneben = v.VerzeichnisAnlegen(v.Dokument.Wurzel.Id, "Daneben");
            Assert.Throws<TresorException>(() => v.Verschieben(oberstes, daneben.Id));
            v.Loeschen(oberstes); // im Papierkorb liegt es im JSON noch etwas tiefer
            tresor.Speichern();
        }
        using var geladen = TresorSitzung.Oeffnen(Speicher, Passwort);
        geladen.Verwaltung.Wiederherstellen(geladen.Verwaltung.Dokument.Papierkorb.Single().Id);
        geladen.Speichern();
    }

    [Test]
    public void Felder_umsortieren_aendern_und_entfernen()
    {
        var s = _v.SchubladeAnlegen(Wurzel, "Karte", Vorlage.Mitgeliefert.Single(x => x.Name == "Kreditkarte"));
        var nummer = s.Felder.Single(f => f.Typ == Feldtyp.Kreditkartennummer);
        Assert.That(nummer.Sensibel, Is.True);

        _v.FeldVerschieben(s.Id, nummer.Id, 0);
        Assert.That(s.Felder[0], Is.SameAs(nummer));
        _v.FeldAendern(s.Id, nummer.Id, "Nr.", Feldtyp.Text, false, "0123");
        Assert.That((nummer.Bezeichnung, nummer.Typ, nummer.Sensibel, nummer.Wert), Is.EqualTo(("Nr.", Feldtyp.Text, false, "0123")));
        _v.FeldEntfernen(s.Id, nummer.Id);
        Assert.That(s.Felder, Has.None.SameAs(nummer));
    }

    [Test]
    public void Schublade_wird_ganz_oder_gar_nicht_geaendert()
    {
        var s = _v.SchubladeAnlegen(Wurzel, "Alt", Vorlage.Mitgeliefert[0]);
        var vorher = s.Felder.ToList();
        Assert.Throws<TresorException>(() => _v.SchubladeAendern(s.Id, "Neu", [Feld.Neu("A", Feldtyp.Text), Feld.Neu(" ", Feldtyp.Text)], "", null));
        Assert.That(s.Name, Is.EqualTo("Alt"));
        Assert.That(s.Felder, Is.EqualTo(vorher));
        _v.SchubladeAendern(s.Id, "Neu", [Feld.Neu("A", Feldtyp.Pin, "0042")], "", null);
        Assert.That(s.Felder.Single().Wert, Is.EqualTo("0042"));
    }

    [Test]
    public void Eigene_Vorlagen_enthalten_keine_Werte_und_keine_doppelten_Namen()
    {
        var s = _v.SchubladeAnlegen(Wurzel, "Fritzbox");
        _v.FeldHinzufuegen(s.Id, Feld.Neu("WLAN", Feldtyp.Passwort, "geheim"));
        var vorlage = _v.VorlageSpeichern("Router", s.Id);
        Assert.That(vorlage.FelderErzeugen(true).Single().Wert, Is.Empty);
        Assert.Throws<TresorException>(() => _v.VorlageSpeichern("router", s.Id));
        Assert.Throws<TresorException>(() => _v.VorlageSpeichern("Leer", s.Id));
        _v.VorlageLoeschen(vorlage.Id);
        Assert.That(s.VorlageId, Is.Null);
        Assert.That(_v.AlleVorlagen, Is.EqualTo(new[] { Vorlage.Leer }));
    }

    [Test]
    public void Schubladen_merken_sich_ihre_eigene_Vorlage()
    {
        var original = _v.SchubladeAnlegen(Wurzel, "Original", Vorlage.Mitgeliefert[0]);
        Assert.That(original.VorlageId, Is.Null);
        var vorlage = _v.VorlageSpeichern("Login", original.Id);
        var neu = _v.SchubladeAnlegen(Wurzel, "Neu", vorlage);
        foreach (var s in new[] { original, neu })
        {
            Assert.That(s.VorlageId, Is.EqualTo(vorlage.Id));
            Assert.That(s.Felder.Select(f => f.VorlagenFeldId), Is.EqualTo(vorlage.Felder.Select(f => (Guid?)f.Id)));
        }

        _v.VorlageSpeichern("Zweite", neu.Id); // die ursprüngliche Zuordnung bleibt
        Assert.That(neu.VorlageId, Is.EqualTo(vorlage.Id));
    }

    [Test]
    public void Leere_und_zu_lange_Namen_werden_abgelehnt()
    {
        Assert.Throws<TresorException>(() => _v.VerzeichnisAnlegen(Wurzel, "  "));
        Assert.Throws<TresorException>(() => _v.SchubladeAnlegen(Wurzel, new string('x', 201)));
    }

    [TestCase("", Staerke.ZuKurz)]
    [TestCase("Kurz1!", Staerke.ZuKurz)]
    [TestCase("aaaaaaaaaaaaaaaa", Staerke.Schwach)]
    [TestCase("123456789012", Staerke.Schwach)]
    [TestCase("Passwort1234!", Staerke.Schwach)]
    [TestCase("P4ssw0rt2026!", Staerke.Schwach)]
    [TestCase("qwertzuiopasdf", Staerke.Schwach)]
    [TestCase("k7#Rw!x9Lq2v", Staerke.Gut)]
    [TestCase("k7#Rw!x9Lq2vT8$mZe5p", Staerke.SehrGut)]
    public void Passwortstaerke(string passwort, Staerke erwartet) =>
        Assert.That(Passwortbewertung.Bewerten(passwort), Is.EqualTo(erwartet));

    [TestCase(Feldtyp.Iban, "DE89 3704 0044 0532 0130 00", true)]
    [TestCase(Feldtyp.Iban, "DE89 3704 0044 0532 0130 01", false)]
    [TestCase(Feldtyp.Kreditkartennummer, "4111 1111 1111 1111", true)]
    [TestCase(Feldtyp.Kreditkartennummer, "4111 1111 1111 1112", false)]
    [TestCase(Feldtyp.Webadresse, "https://creahouse.de/konto", true)]
    [TestCase(Feldtyp.Webadresse, "creahouse.de", true)]
    [TestCase(Feldtyp.Webadresse, "javascript:alert(1)", false)]
    [TestCase(Feldtyp.Webadresse, "file:///C:/Windows", false)]
    [TestCase(Feldtyp.Email, "a@b.de", true)]
    [TestCase(Feldtyp.Email, "a.b.de", false)]
    [TestCase(Feldtyp.Telefonnummer, "+49 (30) 123-456", true)]
    [TestCase(Feldtyp.Telefonnummer, "null drei null", false)]
    [TestCase(Feldtyp.Postleitzahl, "01067", true)]
    [TestCase(Feldtyp.Postleitzahl, "1", false)]
    [TestCase(Feldtyp.Datum, "24.12.2026", true)]
    [TestCase(Feldtyp.Datum, "31.02.2026", false)]
    [TestCase(Feldtyp.Zahl, "1.234,56", true)]
    [TestCase(Feldtyp.Zahl, "zwölf", false)]
    [TestCase(Feldtyp.Pin, "0042", true)]
    [TestCase(Feldtyp.Pin, "12a4", false)]
    [TestCase(Feldtyp.Passwort, "beliebig", true)]
    [TestCase(Feldtyp.Iban, "", true)]
    public void Feldpruefung_gibt_passende_Hinweise(Feldtyp typ, string wert, bool plausibel) =>
        Assert.That(Feldpruefung.Pruefen(typ, wert), plausibel ? Is.Null : Is.Not.Null);

    [Test]
    public void Iban_Hinweis_nennt_ein_gueltiges_Beispiel_und_falsche_Laenge()
    {
        Assert.That(Feldpruefung.Pruefen(Feldtyp.Iban, Iban.Beispiel), Is.Null);
        Assert.That(Feldpruefung.Pruefen(Feldtyp.Iban, "DE89 3704 0044 0532 0130 01"), Does.Contain("Prüfziffer"));
        Assert.That(Feldpruefung.Pruefen(Feldtyp.Iban, "DE89 3704 0044 0532 0130"), Does.Contain("22 Stellen, eingegeben sind 20").And.Contain(Iban.Beispiel));
    }
}
