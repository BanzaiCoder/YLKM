using Ylkm.Core.Modell;

namespace Ylkm.Core.Tests;

public class ErweiterungTests
{
    private Tresorverwaltung _v = null!;
    private Vorlage _vorlage = null!;
    private Guid Wurzel => _v.Dokument.Wurzel.Id;

    [SetUp]
    public void Neu()
    {
        _v = new Tresorverwaltung(new TresorDokument());
        _vorlage = _v.VorlageAnlegen("Router", [F("Modell"), F("Nutzer"), F("Kennwort", Feldtyp.Passwort), F("Notiz")]);
    }

    private static VorlagenFeld F(string name, Feldtyp typ = Feldtyp.Text) => new(name, typ, typ.IstStandardmaessigSensibel());

    private Tresorschublade Schublade(string name, params string[] werte)
    {
        var s = _v.SchubladeAnlegen(Wurzel, name, _vorlage);
        for (int i = 0; i < werte.Length; i++) s.Felder[i].Wert = werte[i];
        return s;
    }

    private static string Text(Tresorschublade s) => string.Join(" ", s.Felder.Select(f => f.Wert.Length > 0 ? $"{f.Bezeichnung}={f.Wert}" : f.Bezeichnung));

    [Test]
    public void Umbenennen_Typ_und_neues_Feld_kommen_in_allen_Schubladen_an()
    {
        var a = Schublade("A", "FB7590", "admin", "geheim");
        var b = Schublade("B");
        var andere = _v.SchubladeAnlegen(Wurzel, "Andere", Vorlage.Mitgeliefert[0]);
        string vorher = Text(andere);
        var f = _vorlage.Felder;
        _v.VorlageAendern(_vorlage.Id, "Router neu", [f[0], f[1] with { Bezeichnung = "Benutzer", Sensibel = true }, F("IP"), f[2] with { Typ = Feldtyp.Pin }, f[3]]);

        Assert.That(Text(a), Is.EqualTo("Modell=FB7590 Benutzer=admin IP Kennwort=geheim Notiz"));
        Assert.That(Text(b), Is.EqualTo("Modell Benutzer IP Kennwort Notiz"));
        Assert.That((a.Felder[1].Sensibel, a.Felder[3].Typ), Is.EqualTo((true, Feldtyp.Pin)));
        Assert.That(Text(andere), Is.EqualTo(vorher));
        Assert.That(_v.VorlageSuchen(_vorlage.Id)!.Name, Is.EqualTo("Router neu"));
    }

    [Test]
    public void Entferntes_Feld_verschwindet_nur_wo_es_leer_ist()
    {
        var voll = Schublade("Voll", "FB7590", "admin");
        var leer = Schublade("Leer", "FB7590", "  ");
        VorlagenFeld[] neu = [_vorlage.Felder[0], _vorlage.Felder[2], _vorlage.Felder[3]];
        Assert.That(_v.AuswirkungPruefen(_vorlage.Id, neu), Is.EqualTo(new Vorlagenauswirkung(2, 1)));
        _v.VorlageAendern(_vorlage.Id, "Router", neu);
        Assert.That(Text(voll), Is.EqualTo("Modell=FB7590 Nutzer=admin Kennwort Notiz"));
        Assert.That(Text(leer), Is.EqualTo("Modell=FB7590 Kennwort Notiz"));

        // Das behaltene Feld gehört nur noch der Schublade
        _v.VorlageAendern(_vorlage.Id, "Router", [neu[0], neu[1]]);
        Assert.That(Text(voll), Is.EqualTo("Modell=FB7590 Nutzer=admin Kennwort"));
    }

    [Test]
    public void Eigene_Anpassungen_der_Schublade_bleiben()
    {
        var s = Schublade("S", "FB7590");
        s.Felder.Insert(1, Feld.Neu("Standort", Feldtyp.Text, "Keller"));
        s.Felder[0].Bezeichnung = "Gerät";
        s.Felder.RemoveAt(4); // Notiz bewusst gelöscht
        var f = _vorlage.Felder;
        _v.VorlageAendern(_vorlage.Id, "Router", [f[0], f[1], f[2], f[3], F("IP")]);
        Assert.That(Text(s), Is.EqualTo("Gerät=FB7590 Standort=Keller Nutzer Kennwort IP"));

        // Umsortieren: eigenes Feld wandert mit seinem Vorgänger
        f = _v.VorlageSuchen(_vorlage.Id)!.Felder;
        _v.VorlageAendern(_vorlage.Id, "Router", [f[4], f[2], f[1], f[0], f[3]]);
        Assert.That(Text(s), Is.EqualTo("IP Kennwort Nutzer Gerät=FB7590 Standort=Keller"));
    }

    [Test]
    public void Zufaellige_Aenderungen_verlieren_nie_einen_Inhalt()
    {
        var zufall = new Random(4711);
        for (int runde = 0; runde < 300; runde++)
        {
            Neu();
            var schubladen = Enumerable.Range(0, 3).Select(i => Schublade($"S{i}")).ToList();
            foreach (var s in schubladen)
            {
                foreach (var feld in s.Felder) if (zufall.Next(2) == 0) feld.Wert = Guid.NewGuid().ToString();
                if (zufall.Next(2) == 0) s.Felder.Insert(zufall.Next(s.Felder.Count + 1), Feld.Neu("Eigenes", Feldtyp.Text, zufall.Next(2) == 0 ? "x" + runde : ""));
            }
            for (int schritt = 0; schritt < 4; schritt++)
            {
                var vorher = schubladen.Select(s => s.Felder.Where(f => f.Wert.Length > 0).Select(f => f.Wert).Order().ToList()).ToList();
                int eigene = schubladen.Sum(s => s.Felder.Count(f => f.Bezeichnung == "Eigenes"));
                var felder = _v.VorlageSuchen(_vorlage.Id)!.Felder.Where(_ => zufall.Next(4) > 0).ToList();
                if (zufall.Next(2) == 0) felder.Insert(zufall.Next(felder.Count + 1), F("Neu" + schritt));
                var gemischt = felder.ToArray();
                if (zufall.Next(2) == 0) zufall.Shuffle(gemischt);
                _v.VorlageAendern(_vorlage.Id, "Router", gemischt);

                Assert.That(schubladen.Select(s => s.Felder.Where(f => f.Wert.Length > 0).Select(f => f.Wert).Order().ToList()), Is.EqualTo(vorher));
                Assert.That(schubladen.Sum(s => s.Felder.Count(f => f.Bezeichnung == "Eigenes")), Is.EqualTo(eigene));
                foreach (var s in schubladen)
                    Assert.That(s.Felder.Where(f => f.VorlagenFeldId is not null).Select(f => f.VorlagenFeldId!.Value), Is.Unique.And.SubsetOf(gemischt.Select(f => f.Id)));
            }
        }
    }

    [Test]
    public void Auch_Schubladen_im_Papierkorb_werden_aktualisiert()
    {
        var verzeichnis = _v.VerzeichnisAnlegen(Wurzel, "V");
        var a = _v.SchubladeAnlegen(verzeichnis.Id, "A", _vorlage);
        var b = _v.SchubladeAnlegen(Wurzel, "B", _vorlage);
        _v.Loeschen(verzeichnis.Id);
        _v.Loeschen(b.Id);
        _v.VorlageAendern(_vorlage.Id, "Router", [_vorlage.Felder[0]]);
        Assert.That((Text(a), Text(b)), Is.EqualTo(("Modell", "Modell")));
    }

    // ---- Vorlage wechseln ----

    [Test]
    public void Wechsel_ordnet_zu_und_kennzeichnet_Unsicheres()
    {
        Feld[] felder =
        [
            Feld.Neu("Kennwort", Feldtyp.Passwort, "geheim"), Feld.Neu("e-mail", Feldtyp.Text, "a@b.de"), Feld.Neu("Login", Feldtyp.Text, "max"),
            Feld.Neu("Kundenkarte", Feldtyp.Text, "K-17"), Feld.Neu("Karten-PIN", Feldtyp.Pin, "4711"), Feld.Neu("Leer", Feldtyp.Text),
        ];
        var login = Vorlage.Mitgeliefert[0]; // Webadresse, Benutzername, E-Mail, Passwort
        var vorschlag = Vorlagenwechsel.Vorschlagen(felder, login);
        Assert.That(vorschlag.Select(z => $"{z.Bisher.Bezeichnung}>{z.Ziel.Feld?.Bezeichnung ?? z.Ziel.Art.ToString()}:{z.Uebereinstimmung}"), Is.EqualTo(new[]
        {
            "Kennwort>Passwort:Vermutet", "e-mail>E-Mail:Genau", "Login>Benutzername:Vermutet", "Kundenkarte>Notizen:Keine", "Karten-PIN>EigenesFeld:Keine",
        }));

        var (neu, notizen) = Vorlagenwechsel.Ausfuehren(login, vorschlag, "Vorhandene Notiz\n");
        Assert.That(neu.Select(f => $"{f.Bezeichnung}={f.Wert}"), Is.EqualTo(new[] { "Webadresse=", "Benutzername=max", "E-Mail=a@b.de", "Passwort=geheim", "Karten-PIN=4711" }));
        Assert.That(notizen, Is.EqualTo("Vorhandene Notiz\nKundenkarte: K-17"));
        Assert.That(neu.Take(4).Select(f => f.VorlagenFeldId), Is.EqualTo(login.Felder.Select(f => (Guid?)f.Id)));
        Assert.That(neu[4].VorlagenFeldId, Is.Null);
    }

    [Test]
    public void Wechsel_verraet_nichts_Sensibles_und_verliert_nichts()
    {
        var geheim = new Feld { Bezeichnung = "Benutzername", Typ = Feldtyp.Text, Sensibel = true, Wert = "streng geheim" };
        var login = Vorlage.Mitgeliefert[0];
        Assert.That(Vorlagenwechsel.Ausfuehren(login, Vorlagenwechsel.Vorschlagen([geheim], login), "").Felder[1].Sensibel, Is.True);
        Assert.Throws<TresorException>(() => Vorlagenwechsel.Ausfuehren(login, [new Feldzuordnung(geheim, new Feldziel(Zielart.Notizen), Uebereinstimmung.Keine)], ""));
        var doppelt = new Feldziel(Zielart.Vorlagenfeld, login.Felder[0]);
        Assert.Throws<TresorException>(() => Vorlagenwechsel.Ausfuehren(login,
            [new Feldzuordnung(geheim, doppelt, Uebereinstimmung.Keine), new Feldzuordnung(Feld.Neu("X", Feldtyp.Text, "y"), doppelt, Uebereinstimmung.Keine)], ""));

        var zufall = new Random(12);
        string[] namen = ["Passwort", "Kennwort", "PIN", "Bank", "IBAN", "Mail", "Webseite", "Kontoinhaber", "Sonstiges", "Karte", ""];
        for (int runde = 0; runde < 500; runde++)
        {
            var felder = Enumerable.Range(0, zufall.Next(8)).Select(i => new Feld
            {
                Bezeichnung = namen[zufall.Next(namen.Length)], Typ = (Feldtyp)zufall.Next(12), Sensibel = zufall.Next(3) == 0, Wert = $"<{runde}-{i}>",
            }).ToList();
            var vorlage = Vorlage.Mitgeliefert[zufall.Next(3)];
            var (neu, notizen) = Vorlagenwechsel.Ausfuehren(vorlage, Vorlagenwechsel.Vorschlagen(felder, vorlage), "");
            foreach (var f in felder)
            {
                var ziel = neu.SingleOrDefault(n => n.Wert == f.Wert);
                Assert.That(ziel is not null ^ notizen.Contains(f.Wert), Is.True, "genau einmal vorhanden");
                if (f.Sensibel) Assert.That(ziel?.Sensibel, Is.True);
            }
        }
    }

    // ---- Kopieren ----

    [Test]
    public void Kopien_werden_fortlaufend_nummeriert()
    {
        var s = Schublade("OnlineShop", "FB7590");
        s.Notizen = "Hinweis";
        Schublade("Danach");
        var a = _v.SchubladeKopieren(s.Id);
        var b = _v.SchubladeKopieren(s.Id);
        var c = _v.SchubladeKopieren(a.Id);
        Assert.That(_v.Dokument.Wurzel.Schubladen.Select(x => x.Name), Is.EqualTo(new[] { "OnlineShop", "OnlineShop_01", "OnlineShop_02", "OnlineShop_03", "Danach" }));
        Assert.That((Text(c), c.Notizen, c.VorlageId), Is.EqualTo((Text(s), "Hinweis", s.VorlageId)));
        Assert.That(s.Felder.Concat(a.Felder).Concat(b.Felder).Concat(c.Felder).Select(f => f.Id), Is.Unique);
        a.Felder[0].Wert = "anders";
        Assert.That(s.Felder[0].Wert, Is.EqualTo("FB7590"));
        _v.Loeschen(b.Id);
        Assert.That(_v.SchubladeKopieren(s.Id).Name, Is.EqualTo("OnlineShop_04"));
    }

    [TestCase("Konto_2026", "Konto_2026_01")]
    [TestCase("Raum_7", "Raum_7_01")]
    [TestCase("Shop_99", "Shop_100")]
    [TestCase("Shop_100", "Shop_101")]
    [TestCase("_01", "_01_01")]
    public void Kopiername_erkennt_Nummern(string name, string erwartet) =>
        Assert.That(Kopiername.Naechster(name, [name]), Is.EqualTo(erwartet));

    [Test]
    public void Kopiername_bleibt_in_der_erlaubten_Laenge()
    {
        string name = new('x', Tresorverwaltung.MaxNamenslaenge);
        Assert.That(Kopiername.Naechster(name, [name]), Has.Length.EqualTo(Tresorverwaltung.MaxNamenslaenge).And.EndsWith("_01"));
    }

    [Test]
    public void Vorlage_kopieren_ist_unabhaengig_vom_Original()
    {
        var s = Schublade("S");
        var kopie = _v.VorlageKopieren(_vorlage.Id);
        Assert.That(kopie.Name, Is.EqualTo("Router_01"));
        Assert.That(_v.VorlageKopieren(_vorlage.Id).Name, Is.EqualTo("Router_02"));
        _v.VorlageAendern(kopie.Id, kopie.Name, []);
        Assert.That(s.Felder, Has.Count.EqualTo(4));
    }

    // ---- Neue Felder in die Vorlage ----

    [Test]
    public void Neues_Feld_kommt_in_Vorlage_und_andere_Schubladen()
    {
        var a = Schublade("A", "FB7590");
        var b = Schublade("B", "FB6690");
        var c = Schublade("C");
        var ip = Feld.Neu("IP", Feldtyp.Text, "10.0.0.1");
        a.Felder.Insert(1, ip);
        c.Felder.Add(Feld.Neu("ip", Feldtyp.Text, "schon da"));
        _v.FelderInVorlageUebernehmen(a.Id, [ip.Id]);
        Assert.That(_v.VorlageSuchen(_vorlage.Id)!.Felder.Select(f => f.Bezeichnung), Is.EqualTo(new[] { "Modell", "IP", "Nutzer", "Kennwort", "Notiz" }));
        Assert.That(Text(a), Is.EqualTo("Modell=FB7590 IP=10.0.0.1 Nutzer Kennwort Notiz"));
        Assert.That(Text(b), Is.EqualTo("Modell=FB6690 IP Nutzer Kennwort Notiz"));
        Assert.That(Text(c), Is.EqualTo("Modell Nutzer Kennwort Notiz ip=schon da")); // nicht doppelt
        Assert.That(a.Felder.Concat(b.Felder).Concat(c.Felder).Select(f => f.VorlagenFeldId), Has.None.Null);
    }

    // ---- Webadressen ----

    [TestCase("domain.de", "https://domain.de")]
    [TestCase(" www.domain.de/pfad?a=b:c ", "https://www.domain.de/pfad?a=b:c")]
    [TestCase("domain.de:8080/x", "https://domain.de:8080/x")]
    [TestCase("192.168.178.1", "https://192.168.178.1")]
    [TestCase("localhost", "https://localhost")]
    [TestCase("//domain.de", "https://domain.de")]
    [TestCase("http://domain.de", "http://domain.de")]
    [TestCase("https://domain.de", "https://domain.de")]
    [TestCase("javascript:alert(1)", "javascript:alert(1)")]
    [TestCase("mailto:a@b.de", "mailto:a@b.de")]
    [TestCase("a@b.de", "a@b.de")]
    [TestCase("noch offen", "noch offen")]
    [TestCase("unbekannt", "unbekannt")]
    [TestCase("", "")]
    public void Webadresse_wird_ergaenzt(string eingabe, string erwartet) =>
        Assert.That(Feldpruefung.WebadresseErgaenzen(eingabe), Is.EqualTo(erwartet));

    [Test]
    public void Doppelter_Vorlagenname_aendert_nichts()
    {
        var s = Schublade("S");
        Assert.Throws<TresorException>(() => _v.VorlageAendern(_vorlage.Id, "leer", []));
        Assert.Throws<TresorException>(() => _v.VorlageAendern(_vorlage.Id, "Router", [F(" ")]));
        Assert.That(s.Felder, Has.Count.EqualTo(4));
        Assert.DoesNotThrow(() => _v.VorlageAendern(_vorlage.Id, "ROUTER", _vorlage.Felder));
    }

    // ---- Suche ----

    [Test]
    public void Suche_findet_Namen_Bezeichnungen_und_offene_Inhalte_aber_nie_sensible()
    {
        var banken = _v.VerzeichnisAnlegen(Wurzel, "Banken");
        var privat = _v.VerzeichnisAnlegen(banken.Id, "Privat");
        var giro = _v.SchubladeAnlegen(privat.Id, "Girokonto");
        giro.Felder.AddRange([Feld.Neu("Bank", Feldtyp.Text, "Café Größer eG"), Feld.Neu("PIN", Feldtyp.Pin, "4711")]);
        _v.Loeschen(_v.SchubladeAnlegen(Wurzel, "Girokonto alt").Id);

        string Treffer(string text) => string.Join(";", Tresorsuche.Suchen(_v.Dokument, text).Select(t => $"{t.Name}|{t.Pfad}|{t.Fundstelle}"));
        Assert.That(Treffer("giro"), Is.EqualTo("Girokonto|Banken › Privat|"));
        Assert.That(Treffer("cafe größ"), Is.EqualTo("Girokonto|Banken › Privat|Bank"));
        Assert.That(Treffer("GIRO pin"), Is.EqualTo("Girokonto|Banken › Privat|PIN"));
        Assert.That(Treffer("bank"), Is.EqualTo("Banken||;Girokonto|Banken › Privat|Bank"));
        Assert.That(Treffer("4711"), Is.Empty);
        giro.Notizen = "Berater Schmidt";
        Assert.That(Treffer("schmidt"), Is.EqualTo("Girokonto|Banken › Privat|Notizen"));
        Assert.That(Treffer("giro xyz"), Is.Empty);
        Assert.That(Treffer("   "), Is.Empty);
    }

    // ---- Passwortgenerator ----

    [Test]
    public void Generator_haelt_Vorgaben_ein()
    {
        for (int i = 0; i < 500; i++)
        {
            string p = Passwortgenerator.Erzeugen(4 + i % 20, Zeichengruppen.Alle, ohneVerwechselbare: true);
            Assert.That(p, Has.Length.EqualTo(4 + i % 20));
            Assert.That(p.Any(char.IsAsciiLetterLower) && p.Any(char.IsAsciiLetterUpper) && p.Any(char.IsAsciiDigit) && p.Any(z => !char.IsAsciiLetterOrDigit(z)), Is.True);
            Assert.That(p.IndexOfAny([.. "0Oo1lI|"]), Is.EqualTo(-1));
        }
        Assert.That(Passwortgenerator.Erzeugen(6, Zeichengruppen.Ziffern, false).All(char.IsAsciiDigit), Is.True);
        Assert.Throws<TresorException>(() => Passwortgenerator.Erzeugen(12, Zeichengruppen.Keine, false));
        Assert.That(Passwortgenerator.Bits(20, Zeichengruppen.Alle, false), Is.EqualTo(20 * Math.Log2(90)).Within(0.01));
    }

    [Test]
    public void Generator_verteilt_gleichmaessig_und_wiederholt_nichts()
    {
        var anzahl = new int[10];
        foreach (char z in string.Concat(Enumerable.Range(0, 2000).Select(_ => Passwortgenerator.Erzeugen(50, Zeichengruppen.Ziffern, false)))) anzahl[z - '0']++;
        Assert.That(anzahl, Is.All.InRange(9500, 10500)); // erwartet 10000, Abweichung über 5 Standardabweichungen
        Assert.That(Enumerable.Range(0, 1000).Select(_ => Passwortgenerator.Erzeugen(16, Zeichengruppen.Alle, false)), Is.Unique);
    }
}
