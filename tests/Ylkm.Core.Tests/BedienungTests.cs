using Ylkm.Core.Modell;

namespace Ylkm.Core.Tests;

public class BedienungTests
{
    [TestCase("de07123412341234123412", "DE07 1234 1234 1234 1234 12")]
    [TestCase("fr1420041010050500013m02606", "FR14 2004 1010 0505 0001 3M02 606")]
    [TestCase(" IBAN: at61 1904-3002 3457 3201 ", "AT61 1904 3002 3457 3201")]
    [TestCase("DE07 1234 1234 1234 1234 12", "DE07 1234 1234 1234 1234 12")]
    [TestCase("kommt noch", "kommt noch")]
    [TestCase("12345678", "12345678")]
    [TestCase("", "")]
    public void Iban_wird_in_die_uebliche_Schreibweise_gebracht(string eingabe, string erwartet)
    {
        Assert.That(Feldpruefung.Vereinheitlichen(Feldtyp.Iban, eingabe), Is.EqualTo(erwartet));
        Assert.That(Feldpruefung.Vereinheitlichen(Feldtyp.Iban, erwartet), Is.EqualTo(erwartet));
        Assert.That(Feldpruefung.Vereinheitlichen(Feldtyp.Text, eingabe), Is.EqualTo(eingabe));
    }

    // Offizielle Beispiele aus dem IBAN-Verzeichnis
    [TestCase("AT611904300234573201")]
    [TestCase("CH9300762011623852957")]
    [TestCase("FR1420041010050500013M02606")]
    [TestCase("GB29NWBK60161331926819")]
    [TestCase("NL91ABNA0417164300")]
    [TestCase("NO9386011117947")]
    [TestCase("MT84MALT011000012345MTLCAST001S")]
    [TestCase("PL61109010140000071219812874")]
    [TestCase("LC55HEMM000100010012001200023015")]
    public void Auslaendische_Iban_gilt_ohne_Hinweis(string iban)
    {
        Assert.That(Iban.Pruefen(iban), Is.Null);
        Assert.That(Iban.Pruefen(iban[..^1]), Does.Contain($"mit {iban[..2]} hat {iban.Length} Stellen, eingegeben sind {iban.Length - 1}"));
    }

    [Test]
    public void Iban_Hinweise_nennen_den_Grund()
    {
        Assert.That(Iban.Pruefen("1234 5678"), Does.Contain("zwei Buchstaben"));
        Assert.That(Iban.Pruefen("DE07 1234 1234 1234 1234 1ä"), Does.Contain("nur aus Buchstaben und Ziffern"));
        Assert.That(Iban.Pruefen("SN08SN0100152000048500003035"), Is.Null, "Land ohne Eintrag wird nur allgemein geprüft");
        Assert.That(Iban.Pruefen("XX07 1234"), Does.Contain("15 bis 34"));
    }

    // ---- Vorlage zurückwechseln ----

    private static readonly Vorlage Bank = Vorlage.Mitgeliefert.Single(v => v.Name == "Bankverbindung");
    private static readonly Vorlage Login = Vorlage.Mitgeliefert.Single(v => v.Name == "Account-Login");

    [Test]
    public void Zurueckgewechselt_steht_alles_wieder_in_den_Feldern()
    {
        var felder = Bank.FelderErzeugen(verknuepfen: true);
        foreach (var f in felder) f.Wert = f.Sensibel ? "4711" : "Wert für " + f.Bezeichnung;
        const string eigene = "Meine Notiz\r\nBank ist nett: wirklich";

        var hin = Vorlagenwechsel.Ausfuehren(Login, Vorlagenwechsel.Vorschlagen(felder, Login, eigene), eigene);
        Assert.That(hin.Notizen, Does.StartWith(eigene).And.Contain("Bank: Wert für Bank"));
        var zurueck = Vorlagenwechsel.Ausfuehren(Bank, Vorlagenwechsel.Vorschlagen(hin.Felder, Bank, hin.Notizen, hin.Herkunft), hin.Notizen, hin.Herkunft);

        Assert.That(zurueck.Notizen, Is.EqualTo(eigene));
        Assert.That(zurueck.Herkunft, Is.Empty);
        Assert.That(zurueck.Felder.Select(f => (f.Bezeichnung, f.Wert)), Is.EquivalentTo(felder.Select(f => (f.Bezeichnung, f.Wert))));
    }

    [Test]
    public void Mehrzeiliges_kehrt_vollstaendig_zurueck_und_Umgeschriebenes_bleibt_Notiz()
    {
        var a = new Vorlage("A", [new VorlagenFeld("Adresse", Feldtyp.TextMehrzeilig, false), new VorlagenFeld("Farbe", Feldtyp.Text, false)]);
        var b = new Vorlage("B", [new VorlagenFeld("Sonstiges", Feldtyp.Text, false)]);
        var felder = a.FelderErzeugen(verknuepfen: true);
        (felder[0].Wert, felder[1].Wert) = ("Weg 1\nHinterhaus: links\n12345 Ort", "rot");
        var hin = Vorlagenwechsel.Ausfuehren(b, Vorlagenwechsel.Vorschlagen(felder, b), "");
        string geaendert = hin.Notizen.Replace("Farbe: rot", "Lieblingsfarbe war rot");

        var zurueck = Vorlagenwechsel.Ausfuehren(a, Vorlagenwechsel.Vorschlagen(hin.Felder, a, geaendert, hin.Herkunft), geaendert, hin.Herkunft);
        Assert.That(zurueck.Felder.Select(f => f.Wert), Is.EqualTo(new[] { "Weg 1\nHinterhaus: links\n12345 Ort", "" }));
        Assert.That(zurueck.Notizen, Is.EqualTo("Lieblingsfarbe war rot"));
    }

    [Test]
    public void Zeilen_ohne_gemerkte_Herkunft_werden_nur_zur_Pruefung_vorgeschlagen()
    {
        // etwa aus Version 1.2, die sich die Herkunft noch nicht gemerkt hat
        var vorschlag = Vorlagenwechsel.Vorschlagen([], Bank, "Bank: Sparkasse\nTelefon morgen: anrufen").Single();
        Assert.That((vorschlag.Bisher.Wert, vorschlag.Uebereinstimmung, vorschlag.AusNotizen), Is.EqualTo(("Sparkasse", Uebereinstimmung.Vermutet, "Bank: Sparkasse")));
        var bleibt = Vorlagenwechsel.Ausfuehren(Bank, [vorschlag with { Ziel = new Feldziel(Zielart.Notizen) }], "Bank: Sparkasse");
        Assert.That(bleibt.Notizen, Is.EqualTo("Bank: Sparkasse"));
    }

    [Test]
    public void Geloeschte_Notiz_bleibt_auch_nicht_als_Herkunft_zurueck()
    {
        var v = new Tresorverwaltung(TresorDokument.Neu());
        var s = v.SchubladeAnlegen(v.Dokument.Wurzel.Id, "Konto");
        Notizherkunft[] herkunft = [new("Bank", Feldtyp.Text, "Bank: Sparkasse")];
        v.SchubladeAendern(s.Id, "Konto", [], "Bank: Sparkasse", null, herkunft);
        Assert.That(s.NotizHerkunft, Is.EqualTo(herkunft));
        v.SchubladeAendern(s.Id, "Konto", [], "", null);
        Assert.That(s.NotizHerkunft, Is.Null);
    }

    // ---- Generator ----

    [Test]
    public void Fortgeschrittene_Vorgaben_werden_eingehalten()
    {
        const Zeichengruppen alle = Zeichengruppen.Kleinbuchstaben | Zeichengruppen.Grossbuchstaben | Zeichengruppen.Ziffern | Zeichengruppen.Satzzeichen
            | Zeichengruppen.Anfuehrungszeichen | Zeichengruppen.Striche | Zeichengruppen.Rechenzeichen | Zeichengruppen.Klammern | Zeichengruppen.Symbole | Zeichengruppen.Umlaute;
        var v = new Generatorvorgaben(11, alle) { Zusaetzlich = "♥", Ausgeschlossen = "abc\"", OhneVerwechselbare = true };
        for (int i = 0; i < 50; i++)
        {
            string p = Passwortgenerator.Erzeugen(v); // so kurz, dass jede der elf Gruppen genau einmal vorkommt
            Assert.That(p, Has.Length.EqualTo(11).And.Contain("♥").And.Contain("'"));
            Assert.That(p.IndexOfAny([.. "abc\"0Oo1lI|"]), Is.EqualTo(-1));
        }
        Assert.That(Passwortgenerator.Pruefen(v with { Laenge = 10 }), Does.Contain("mindestens 11"));
        Assert.That(Passwortgenerator.Erzeugen(v with { Laenge = 4, AusJederGruppe = false }), Has.Length.EqualTo(4));
        Assert.That(Passwortgenerator.Bits(new Generatorvorgaben(64, 0) { Zusaetzlich = "0123456789abcdef" }), Is.EqualTo(256));
        Assert.That(Passwortgenerator.Pruefen(new Generatorvorgaben(8, Zeichengruppen.Ziffern) { Ausgeschlossen = "0123456789" }), Is.Not.Null);
    }

    private static string Phrase(Wortschatz schatz, int woerter) => Passphrasengenerator.Erzeugen(schatz, woerter, " ", Schreibweise.Klein, false);

    [Test]
    public void Passphrasen()
    {
        Assert.That(Passphrasengenerator.Woerter(Wortschatz.Deutsch), Has.Count.EqualTo(7776).And.Unique);
        Assert.That(Passphrasengenerator.Woerter(Wortschatz.Englisch), Has.Count.EqualTo(7772).And.Unique);
        foreach (var schatz in Enum.GetValues<Wortschatz>())
            Assert.That(Passphrasengenerator.Woerter(schatz), Is.All.Match("^[a-z]+$"));
        Assert.That(Passphrasengenerator.Bits(Wortschatz.Deutsch, 6, false), Is.EqualTo(77.5).Within(0.1));
        string p = Passphrasengenerator.Erzeugen(Wortschatz.Deutsch, 6, " ", Schreibweise.GrosserAnfang, mitZahl: true);
        Assert.That(p.Split(' '), Has.Length.EqualTo(6).And.All.Match("^[A-Z][a-z]+[0-9]?$"));
        Assert.That(p.Count(char.IsAsciiDigit), Is.EqualTo(1));
        Assert.That(Enumerable.Range(0, 500).Select(_ => Phrase(Wortschatz.Deutsch, 5)), Is.Unique);
    }

    [Test]
    public void Sprachmix_enthaelt_immer_beide_Sprachen()
    {
        var deutsch = Passphrasengenerator.Woerter(Wortschatz.Deutsch).ToHashSet();
        var englisch = Passphrasengenerator.Woerter(Wortschatz.Englisch).ToHashSet();
        for (int i = 0; i < 200; i++)
        {
            string[] teile = Phrase(Wortschatz.SprachMix, 3).Split(' ');
            Assert.That(teile.Any(w => !englisch.Contains(w)) && teile.Any(w => !deutsch.Contains(w)), Is.True);
        }
    }

    [Test]
    public void Aussprechbare_Saetze_in_jeder_Laenge()
    {
        for (int n = Passphrasengenerator.MinWoerter; n <= Passphrasengenerator.MaxWoerter; n++)
        {
            string satz = Phrase(Wortschatz.Aussprechbar, n);
            TestContext.Out.WriteLine($"{Passphrasengenerator.Bits(Wortschatz.Aussprechbar, n, false):0} Bit: {satz}");
            Assert.That(satz.Split(' '), Has.Length.EqualTo(n));
        }
        Assert.That(Passphrasengenerator.Bits(Wortschatz.Aussprechbar, 10, false), Is.GreaterThan(75));
    }
}
