using System.Buffers.Binary;
using System.Security.Cryptography;
using Ylkm.Core.Krypto;
using Ylkm.Core.Modell;
using Ylkm.Core.Speicherung;

namespace Ylkm.Core.Tests;

public class SitzungTests : TresorTest
{
    [Test]
    public void Speichern_und_Laden_erhaelt_alle_Angaben()
    {
        Guid schubladenId;
        using (var tresor = NeuerTresor())
        {
            var v = tresor.Verwaltung;
            var privat = v.VerzeichnisAnlegen(v.Dokument.Wurzel.Id, "Privat & Büro");
            var bank = v.VerzeichnisAnlegen(privat.Id, "Banken");
            var schublade = v.SchubladeAnlegen(bank.Id, "Girokonto");
            schubladenId = schublade.Id;
            foreach (var typ in Enum.GetValues<Feldtyp>())
                v.FeldHinzufuegen(schublade.Id, Feld.Neu(typ.Anzeigename(), typ, $"0{(int)typ}7 ÄÖÜß € \"<>\\\n漢 😀"));
            v.Loeschen(v.SchubladeAnlegen(privat.Id, "Alt").Id);
            v.VorlageSpeichern("Meine Vorlage", schublade.Id);
            tresor.Speichern();
        }

        using var geladen = TresorSitzung.Oeffnen(Speicher, Passwort);
        var d = geladen.Verwaltung.Dokument;
        var felder = geladen.Verwaltung.SchubladeSuchen(schubladenId)!.Felder;
        Assert.That(d.Wurzel.Unterverzeichnisse.Single().Name, Is.EqualTo("Privat & Büro"));
        Assert.That(felder, Has.Count.EqualTo(Enum.GetValues<Feldtyp>().Length));
        foreach (var feld in felder)
        {
            Assert.That(feld.Wert, Is.EqualTo($"0{(int)feld.Typ}7 ÄÖÜß € \"<>\\\n漢 😀"));
            Assert.That(feld.Sensibel, Is.EqualTo(feld.Typ.IstStandardmaessigSensibel()));
        }
        Assert.That(d.Papierkorb.Single().Schublade!.Name, Is.EqualTo("Alt"));
        Assert.That(d.Vorlagen[^1].Felder, Has.Count.EqualTo(felder.Count));
    }

    [TestCase("Falsches-Passwort-1")]
    [TestCase("richtiges-Passwort-1")]
    [TestCase("Richtiges-Passwort-1 ")]
    [TestCase("")]
    public void Falsches_Masterpasswort_wird_abgelehnt(string falsch)
    {
        NeuerTresor().Dispose();
        Assert.Throws<FalschesMasterpasswortException>(() => TresorSitzung.Oeffnen(Speicher, falsch));
    }

    [Test]
    public void Jedes_veraenderte_Byte_faellt_auf()
    {
        NeuerTresor().Dispose();
        byte[] original = File.ReadAllBytes(Speicher.Pfad);
        for (int i = 0; i < original.Length; i++)
        {
            byte[] kaputt = [.. original];
            kaputt[i] ^= 1;
            Assert.That(() => Tresorformat.KopfLesen(kaputt),
                Throws.InstanceOf<TresorBeschaedigtException>().Or.InstanceOf<TresorVersionException>(), $"Byte {i}");
        }
    }

    [Test]
    public void Manipulation_mit_passender_Pruefsumme_faellt_trotzdem_auf()
    {
        NeuerTresor().Dispose();
        byte[] original = File.ReadAllBytes(Speicher.Pfad);
        // Salt, verpackter Datenschlüssel und dessen Prüfwert
        foreach (int stelle in new[] { 24, 56, 68, 100, 115 })
        {
            byte[] kaputt = [.. original];
            kaputt[stelle] ^= 1;
            File.WriteAllBytes(Speicher.Pfad, MitPruefsumme(kaputt));
            Assert.Throws<FalschesMasterpasswortException>(() => TresorSitzung.Oeffnen(Speicher, Passwort), $"Stelle {stelle}");
        }
        // Salt und Nonce des Speichervorgangs, Inhalt, Prüfwert: Hier stimmt das Passwort nachweislich
        foreach (int stelle in new[] { 116, 148, 160, 500, original.Length - 33 })
        {
            byte[] kaputt = [.. original];
            kaputt[stelle] ^= 1;
            File.WriteAllBytes(Speicher.Pfad, MitPruefsumme(kaputt));
            Assert.Throws<TresorBeschaedigtException>(() => TresorSitzung.Oeffnen(Speicher, Passwort), $"Stelle {stelle}");
        }
    }

    [Test]
    public void Der_Dateikopf_ist_mit_authentifiziert()
    {
        NeuerTresor().Dispose();
        byte[] datei = File.ReadAllBytes(Speicher.Pfad);
        byte[] abgeleitet = Schluesselableitung.Ableiten(Passwort, datei[24..56], Schnell);
        var kopf = Tresorformat.KopfLesen(datei);
        byte[] schluessel = Tresorformat.Auspacken(kopf, abgeleitet);
        Assert.That(() => Tresorformat.Entschluesseln(datei, schluessel), Throws.Nothing);
        datei[16] ^= 4; // Iterationen: Der richtige Schlüssel allein reicht dann nicht mehr
        Assert.Throws<System.Security.Cryptography.AuthenticationTagMismatchException>(() => Tresorformat.Entschluesseln(datei, schluessel));
        Assert.Throws<FalschesMasterpasswortException>(() => Tresorformat.Auspacken(kopf with { Kdf = kopf.Kdf with { Iterationen = 5 } }, abgeleitet));
    }

    [Test]
    public void Abgeschnittene_leere_und_fremde_Dateien_werden_erkannt()
    {
        NeuerTresor().Dispose();
        byte[] original = File.ReadAllBytes(Speicher.Pfad);
        byte[][] faelle = [[], [1, 2, 3], original[..8], original[..100], original[..^1], [.. original, 0], new byte[5000]];
        foreach (byte[] inhalt in faelle)
        {
            File.WriteAllBytes(Speicher.Pfad, inhalt);
            Assert.Throws<TresorBeschaedigtException>(() => TresorSitzung.Oeffnen(Speicher, Passwort), $"{inhalt.Length} Byte");
        }
    }

    [Test]
    public void Extreme_Aufwandswerte_in_praeparierter_Datei_werden_abgelehnt()
    {
        NeuerTresor().Dispose();
        byte[] datei = File.ReadAllBytes(Speicher.Pfad);
        BinaryPrimitives.WriteInt32LittleEndian(datei.AsSpan(12), int.MaxValue);
        File.WriteAllBytes(Speicher.Pfad, MitPruefsumme(datei));
        Assert.Throws<TresorBeschaedigtException>(() => TresorSitzung.Oeffnen(Speicher, Passwort));
    }

    [Test]
    public void Neuere_Formatversion_wird_als_solche_gemeldet()
    {
        NeuerTresor().Dispose();
        byte[] datei = File.ReadAllBytes(Speicher.Pfad);
        datei[8] = 3;
        File.WriteAllBytes(Speicher.Pfad, datei);
        Assert.Throws<TresorVersionException>(() => TresorSitzung.Oeffnen(Speicher, Passwort));
    }

    [Test]
    public void Neuer_Tresor_verlangt_sicheres_Passwort_und_ueberschreibt_nichts()
    {
        Assert.Throws<TresorException>(() => TresorSitzung.Erstellen(Speicher, "elf-Zeichen"));
        Assert.Throws<TresorException>(() => TresorSitzung.Erstellen(Speicher, "😀😀😀😀😀😀"));
        Assert.Throws<TresorException>(() => TresorSitzung.Erstellen(Speicher, Passwort, Schnell));
        Assert.That(Speicher.Vorhanden, Is.False);

        File.WriteAllText(Speicher.Pfad, "wichtig");
        Assert.Throws<TresorException>(() => TresorSitzung.Erstellen(Speicher, Passwort));
        Assert.That(File.ReadAllText(Speicher.Pfad), Is.EqualTo("wichtig"));
    }

    [Test]
    public void Neuer_Tresor_nutzt_64_MB_und_3_Iterationen()
    {
        TresorSitzung.Erstellen(Speicher, Passwort).Dispose();
        using var tresor = TresorSitzung.Oeffnen(Speicher, Passwort);
        Assert.That(Tresorformat.KopfLesen(File.ReadAllBytes(Speicher.Pfad)).Kdf, Is.EqualTo(new KdfParameter(65536, 3, 4)));
    }

    [TestCase(true, 0)]
    [TestCase(false, 2)]
    public void Masterpasswort_aendern(bool backupsLoeschen, int erwarteteBackups)
    {
        const string neu = "Ganz-neues-Passwort-2";
        using (var tresor = NeuerTresor())
        {
            tresor.Speichern();
            byte[] vorher = File.ReadAllBytes(Speicher.Pfad);
            Assert.Throws<FalschesMasterpasswortException>(() => tresor.MasterpasswortAendern("Falsches-Passwort-1", neu, true));
            Assert.Throws<TresorException>(() => tresor.MasterpasswortAendern(Passwort, "kurz", true));
            Assert.That(File.ReadAllBytes(Speicher.Pfad), Is.EqualTo(vorher));

            tresor.MasterpasswortAendern(Passwort, neu, backupsLoeschen);
            Assert.That(Speicher.Backups(), Has.Count.EqualTo(erwarteteBackups));
            Assert.That(tresor.MasterpasswortStimmt(neu), Is.True);
            Assert.That(tresor.MasterpasswortStimmt(Passwort), Is.False);
            tresor.Speichern();
        }
        Assert.Throws<FalschesMasterpasswortException>(() => TresorSitzung.Oeffnen(Speicher, Passwort));
        TresorSitzung.Oeffnen(Speicher, neu).Dispose();
    }

    [Test]
    public void Nach_dem_Sperren_ist_kein_Zugriff_mehr_moeglich()
    {
        var tresor = NeuerTresor();
        tresor.Dispose();
        Assert.That(tresor.IstGesperrt, Is.True);
        Assert.Throws<TresorException>(() => _ = tresor.Verwaltung);
        Assert.Throws<TresorException>(() => tresor.Speichern());
        Assert.Throws<TresorException>(() => tresor.MasterpasswortStimmt(Passwort));
    }

    [Test]
    public void Fremde_Aenderung_wird_nicht_stillschweigend_ueberschrieben()
    {
        NeuerTresor().Dispose();
        using var pc = TresorSitzung.Oeffnen(Speicher, Passwort);
        using (var smartphone = TresorSitzung.Oeffnen(Speicher, Passwort))
        {
            smartphone.Verwaltung.VerzeichnisAnlegen(smartphone.Verwaltung.Dokument.Wurzel.Id, "Vom Smartphone");
            smartphone.Speichern();
        }

        Assert.Throws<TresorKonfliktException>(() => pc.Speichern());
        pc.Speichern(fremdeAenderungUeberschreiben: true);
        pc.Speichern();

        // Der überschriebene Stand liegt im neuesten Backup
        using var backup = TresorSitzung.Oeffnen(new DateiSpeicher(Speicher.Backups()[0]), Passwort);
        Assert.That(backup.Verwaltung.Dokument.Wurzel.Unterverzeichnisse.Single().Name, Is.EqualTo("Vom Smartphone"));
    }

    [Test]
    public void Tresor_aus_v03_mit_eigener_Vorlage_laesst_sich_weiter_nutzen()
    {
        const string alt = """
            {"Schema":1,"Wurzel":{"Id":"00000000-0000-0000-0000-000000000001","Name":"Tresor","Unterverzeichnisse":[],"Schubladen":[]},
            "Papierkorb":[],"EigeneVorlagen":[{"Name":"Router","Felder":[{"Bezeichnung":"WLAN","Typ":"Passwort","Sensibel":true},{"Bezeichnung":"IP","Typ":"Text","Sensibel":false}]}]}
            """;
        var dokument = DokumentSerialisierung.Lesen(System.Text.Encoding.UTF8.GetBytes(alt));
        var vorlage = dokument.Vorlagen.Single(v => v.Name == "Router");
        Assert.That(dokument.Schema, Is.EqualTo(TresorDokument.AktuellesSchema));
        Assert.That(new[] { vorlage.Id, vorlage.Felder[0].Id, vorlage.Felder[1].Id, Guid.Empty }, Is.Unique);

        using var puffer = DokumentSerialisierung.Schreiben(dokument);
        var neu = DokumentSerialisierung.Lesen(puffer.Inhalt).Vorlagen.Single(v => v.Name == "Router");
        Assert.That(neu.Id, Is.EqualTo(vorlage.Id));
        Assert.That(neu.Felder, Is.EqualTo(vorlage.Felder));
    }

    [Test]
    public void Tresor_aus_v10_wird_ohne_Verlust_uebernommen()
    {
        static string Feld(string name, string typ, string wert, bool sensibel = false) =>
            $$"""{"Id":"{{Guid.NewGuid()}}","Bezeichnung":"{{name}}","Typ":"{{typ}}","Sensibel":{{(sensibel ? "true" : "false")}},"Wert":"{{wert}}"}""";
        static string Schublade(string name, params string[] felder) =>
            $$"""{"Id":"{{Guid.NewGuid()}}","Name":"{{name}}","Felder":[{{string.Join(",", felder)}}],"ErstelltAm":"2026-12-25T00:00:00+00:00","GeaendertAm":"2026-12-25T00:00:00+00:00"}""";
        string login = Schublade("Shop", Feld("Webadresse", "Webadresse", "https://a.de"), Feld("Benutzername", "Text", "max"), Feld("E-Mail", "Email", ""),
            Feld("Passwort", "Passwort", "geheim", true), Feld("Notizen", "TextMehrzeilig", "Zeile 1\\nZeile 2"));
        string eigene = Schublade("Eigen", Feld("Code", "Pin", "1", true), Feld("Notizen", "TextMehrzeilig", "verdeckt", true));
        string alt = $$"""{"Schema":2,"Wurzel":{"Id":"{{Guid.NewGuid()}}","Name":"Tresor","Unterverzeichnisse":[],"Schubladen":[{{login}},{{eigene}}]},"Papierkorb":[],"EigeneVorlagen":[]}""";

        var d = DokumentSerialisierung.Lesen(System.Text.Encoding.UTF8.GetBytes(alt.Replace("\\\\", "\\")));
        var shop = d.Wurzel.Schubladen[0];
        Assert.That(shop.Notizen, Is.EqualTo("Zeile 1\nZeile 2"));
        Assert.That(shop.Felder.Select(f => f.Wert), Is.EqualTo(new[] { "https://a.de", "max", "", "geheim" }));
        Assert.That(d.Vorlagen.Select(v => v.Name), Is.EqualTo(new[] { "Account-Login", "Bankverbindung", "Kreditkarte" }));
        Assert.That(shop.VorlageId, Is.EqualTo(d.Vorlagen[0].Id));
        Assert.That(d.Wurzel.Schubladen[1].Felder, Has.Count.EqualTo(2)); // sensible Notizen bleiben verdeckt
        Assert.That(d.Wurzel.Schubladen[1].VorlageId, Is.Null);
    }

    [Test]
    public void Haeufiges_Speichern_verdraengt_aeltere_Backups_nicht()
    {
        var uhr = new Uhr();
        using var tresor = TresorSitzung.ErstellenOhneStaerkepruefung(Speicher, Passwort, Schnell, uhr);
        for (int i = 0; i < 30; i++) tresor.Speichern();
        Assert.That(Speicher.Backups(), Has.Count.EqualTo(1));
        uhr.Jetzt += TresorSitzung.BackupAbstand;
        for (int i = 0; i < 30; i++) tresor.Speichern();
        Assert.That(Speicher.Backups(), Has.Count.EqualTo(2));
    }

    private sealed class Uhr : TimeProvider
    {
        public DateTimeOffset Jetzt { get; set; } = DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow() => Jetzt;
    }

    private static byte[] MitPruefsumme(byte[] datei)
    {
        SHA256.HashData(datei.AsSpan(0, datei.Length - 32), datei.AsSpan(datei.Length - 32));
        return datei;
    }
}
