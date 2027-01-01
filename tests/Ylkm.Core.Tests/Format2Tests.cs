using System.Text;
using Ylkm.Core.Krypto;
using Ylkm.Core.Modell;
using Ylkm.Core.Speicherung;

namespace Ylkm.Core.Tests;

/// <summary>Dateiformat 2 und die Härtungen aus Version 1.5.2.</summary>
public class Format2Tests : TresorTest
{
    // Mit Python (argon2-cffi und cryptography) erzeugt, also unabhängig von diesem Programm.
    private const string Referenz2 =
        "UFdUUkVTT1ICAAEBAAQAAAEAAAACAAAAWZ3sjyY2DXmCeCNu3pjzqiIGHMQGVsulq1JTeO79Y9m2pkjih3i7j2WHy01XCnh/b+dcxzhbQajs4BQRN3tgb+DCywtsBvpwDT/dUBz6amQXZj4q4kab45uh3nAV056Ty7/zo+CUDE0YqeXg6RdpYSzrVeUCiZVDSJZq8g4+nmmyA2wNzm+I++W77t8UsBtMmAHjh2EyOWlb33QdoNZ4zI4k8UGpp1CEmy+wzWCN4avTQcebcSD39BuEb6NwO1DvgPT9fYPTPMj2YoXdy6P90Qe7A9jE9NjNUiZ5YZfV0Bx3hEJJpg38F0V3WD+e6hTUiSaDcVdyR3jDeJkcLFyuL/1Xh0OKY9XImwSFhf50h3dR6CYSUI4Rzclm7SAalfAVrovIgIkKbUaces79kF4uclvIPfW3Q80YTI8XOS1voZvSQZygXP4Ri4CRDXplGcBod2qY0Wl8z9ii+ocwq1mBguIZQ7M761KTvHv3IoLTQc5tPcv2HihophYv0wFW58MkANufq+LPilljwctY1aC+XMl0yU4WO3df/D2nz0+hlnZlJewgiCm5334PQ0OJPlOwGMMzE6YFFanSEcDlvi6rkeG2YRrKg7cSz45HxzQEtbnem/TNpZYAFaKEW5cE/VjwSQpODTq4/MepJ6h5MAlo0nk/FuL2j/3sIrKH1Q9etZdD8fDOhmLEa8mfYLV9zBX51x8fKyX84z3OYXLjqm3Ywl7noRQp6p0ZQm4DJ6RZbgsfax2R+hajb63VSd9LfVVMZlMzdwKcvIEFm4T+VSMf7OFbv4Hpe68RiUwpS4Okmabn+BtIl6RxPZzk+OL/oYaI1XlJTQT5IKJSDBreO43m1v5wGP7ticrutP1y4N71SG4dJE/UrMj2SMegotimkObvX28V/xFb7awryps6ygzYifobNJV6DFPI";

    private const string Referenz1 =
        "UFdUUkVTT1IBAAEBAAQAAAEAAAACAAAAY0ea1poJCyWCd+yPum+ZQZov+ySJgVEGV8lEzNEUjpdjR5rWmgkLJYJ37I+qHAxRLrnxs5imNWAXd+UEJf1NCFepEhIxF5XCPNFkshu/gzXSkuvhwBg1/q34vupnVo6oclvGEg0h+UVGVwgKpsrcUozJNGCcvlOp8egJKvpTWqp4HRZLZ4tmCGdeZWRTQr/979K5jqCLqU/yjKerV5D31Dkh9rRJpVPauOQm67al4GhMO8t2HOEgkGxbF8PAN7RPDtYX23s+dOXd9LgnMK1xQXYNiyE/I7fEbIWG9DI7CkBYw4WUoromDjtIz0UkHpaoYHU9Mg4CJ8BR8PQY7hotruAZ2E/4EtteH3rrhvie64M5Y4COt23KWOh7oRRn9VbeT75uhF6PYEcb/xS17tE9fiikXYjjG/8g2h2j5kDsAFasqGZ9uGUsrDgxGuOH9P3cUpbozNnwd0wC63OF/gA2A10h2QWsh4lmd07BMfACxUT7P2ts6alM8cBpsInof8mYBig13bh6w7yYUKIkFORWQjOk6tpQDJx6o5vw1LUzVTGtYLRQc3yTTDGrLX+/M5epAdXw1QOYy1ApfmqsM0nNYcP1ol76wUGYfgk7Ppy/kC4kkjnMDu0ZVcsrwpzP1Jqitan9hbToETMSrYJyYZYGGLJ+i+mDRumC3YTkYFdyx3cnhBpfPi/YSJoikjk5/NwyVs92nKV2xbYyzShtsd4azxgaoyndrvfRDlCR";

    [Test]
    public void Version_2_aus_fremder_Implementierung_laesst_sich_oeffnen()
    {
        File.WriteAllBytes(Speicher.Pfad, Convert.FromBase64String(Referenz2));
        using var tresor = TresorSitzung.Oeffnen(Speicher, "Referenz-Passwort-2");
        Assert.That(tresor.Verwaltung.Dokument.Wurzel.Schubladen.Single().Felder.Single().Wert, Is.EqualTo("0042"));
    }

    [Test]
    public void Version_1_wird_beim_Speichern_umgestellt_und_bleibt_als_Backup()
    {
        byte[] alt = Convert.FromBase64String(Referenz1);
        File.WriteAllBytes(Speicher.Pfad, alt);
        Assert.Throws<FalschesMasterpasswortException>(() => TresorSitzung.Oeffnen(Speicher, "Referenz-Passwort-9"));
        using (var tresor = TresorSitzung.Oeffnen(Speicher, "Referenz-Passwort-1"))
        {
            Assert.That(File.ReadAllBytes(Speicher.Pfad), Is.EqualTo(alt), "Öffnen allein ändert nichts");
            Assert.That(tresor.MasterpasswortStimmt("Referenz-Passwort-1"), Is.True);
            Assert.That(tresor.MasterpasswortStimmt("Referenz-Passwort-9"), Is.False);
            tresor.Speichern();
        }
        Assert.That(File.ReadAllBytes(Speicher.Pfad)[8], Is.EqualTo(2));
        Assert.That(File.ReadAllBytes(Speicher.Backups().Single()), Is.EqualTo(alt));
        using var neu = TresorSitzung.Oeffnen(Speicher, "Referenz-Passwort-1");
        Assert.That(neu.Verwaltung.Dokument.Wurzel.Schubladen.Single().Name, Is.EqualTo("Bäckerei-Login"));
    }

    [Test]
    public void Oeffnen_mit_hinterlegtem_Schluessel_bis_zur_Aenderung_des_Passworts()
    {
        byte[] schluessel;
        using (var tresor = NeuerTresor()) schluessel = tresor.SchluesselKopie();
        using (var tresor = TresorSitzung.Oeffnen(Speicher, schluessel))
        {
            tresor.Verwaltung.SchubladeAnlegen(tresor.Verwaltung.Dokument.Wurzel.Id, "Per Finger");
            tresor.Speichern();
            Assert.That(tresor.MasterpasswortStimmt(Passwort), Is.True);
        }
        TresorSitzung.Oeffnen(Speicher, Passwort).Dispose();
        TresorSitzung.Oeffnen(Speicher, schluessel).Dispose();
        using (var tresor = TresorSitzung.Oeffnen(Speicher, Passwort)) tresor.MasterpasswortAendern(Passwort, "Ganz-neues-Passwort-2", false, kdfAnheben: false);
        Assert.Throws<SchluesselVeraltetException>(() => TresorSitzung.Oeffnen(Speicher, schluessel));
        Assert.Throws<SchluesselVeraltetException>(() => TresorSitzung.Oeffnen(Speicher, new byte[32]));
        Assert.Throws<SchluesselVeraltetException>(() => TresorSitzung.Oeffnen(Speicher, new byte[5]));

        File.WriteAllBytes(Speicher.Pfad, Convert.FromBase64String(Referenz1));
        Assert.Throws<SchluesselVeraltetException>(() => TresorSitzung.Oeffnen(Speicher, schluessel));
    }

    [Test]
    public void Schwache_Ableitung_wird_mit_dem_Passwort_angehoben()
    {
        using var tresor = NeuerTresor();
        tresor.MasterpasswortAendern(Passwort, "Ganz-neues-Passwort-2", false);
        Assert.That(Tresorformat.KopfLesen(File.ReadAllBytes(Speicher.Pfad)).Kdf, Is.EqualTo(KdfParameter.Standard));
    }

    /// <summary>Schreibt vollständig, meldet dann aber einen Fehler.</summary>
    private sealed class Wackelig(ITresorSpeicher echt) : ITresorSpeicher
    {
        public int Fehler { get; set; }
        public bool Vorhanden => echt.Vorhanden;
        public byte[] Lesen() => echt.Lesen();
        public void BackupsLoeschen() => echt.BackupsLoeschen();
        public void Schreiben(ReadOnlySpan<byte> inhalt, bool mitBackup)
        {
            echt.Schreiben(inhalt, mitBackup);
            if (Fehler-- > 0) throw new IOException("Test");
        }
    }

    [Test]
    public void Misslingt_der_Passwortwechsel_gilt_wieder_das_alte()
    {
        var wackelig = new Wackelig(Speicher);
        using var tresor = TresorSitzung.ErstellenOhneStaerkepruefung(wackelig, Passwort, Schnell);
        wackelig.Fehler = 1;
        Assert.Throws<IOException>(() => tresor.MasterpasswortAendern(Passwort, "Ganz-neues-Passwort-2", false, kdfAnheben: false));
        TresorSitzung.Oeffnen(Speicher, Passwort).Dispose();
        tresor.Speichern();
        wackelig.Fehler = 2;
        Assert.That(Assert.Throws<TresorException>(() => tresor.MasterpasswortAendern(Passwort, "Ganz-neues-Passwort-2", false, kdfAnheben: false))!.Message, Does.Contain("beide merken"));
    }

    [TestCase(1024 * 1024, 1, 4)]
    [TestCase(65536, 20, 4)]
    [TestCase(256 * 1024, 3, 4)]
    [TestCase(65536, 3, 17)]
    [TestCase(65536, 0, 4)]
    [TestCase(-1, 1, 1)]
    public void Uebertriebener_Aufwand_wird_abgelehnt(int speicher, int iterationen, int bahnen)
    {
        Assert.That(new KdfParameter(speicher, iterationen, bahnen).IstZulaessig, Is.False);
        Assert.That(KdfParameter.Standard.IstStarkGenug, Is.True);
    }

    [Test]
    public void Lesen_haelt_die_Grenze_ein()
    {
        Assert.That(Dateihilfe.BegrenztLesen(new MemoryStream(new byte[100]), 99), Is.Null);
        Assert.That(Dateihilfe.BegrenztLesen(new MemoryStream(new byte[100]), 100), Has.Length.EqualTo(100));
        Assert.That(Dateihilfe.BegrenztLesen(new OhneLaenge(new byte[200_000]), 199_999), Is.Null);
        Assert.That(Dateihilfe.BegrenztLesen(new OhneLaenge(new byte[200_000]), 200_000), Has.Length.EqualTo(200_000));
    }

    private sealed class OhneLaenge(byte[] daten) : MemoryStream(daten)
    {
        public override bool CanSeek => false;
        public override long Length => throw new NotSupportedException();
    }

    [Test]
    public void Schreiben_laesst_nichts_Halbes_zurueck()
    {
        string pfad = Path.Combine(Ordner, "a.txt");
        Dateihilfe.SicherSchreiben(pfad, "eins"u8);
        Assert.Throws<IOException>(() => Dateihilfe.SicherSchreiben(pfad, "zwei"u8, ersetzen: false));
        Assert.That(File.ReadAllText(pfad), Is.EqualTo("eins"));
        Assert.That(Directory.GetFiles(Ordner), Has.Length.EqualTo(1));
    }

    [Test]
    public void Freigegebener_Puffer_laesst_sich_nicht_weiterbenutzen()
    {
        var puffer = new GeheimerPuffer(16);
        puffer.Dispose();
        Assert.Throws<ObjectDisposedException>(() => _ = puffer.Inhalt.Length);
        Assert.Throws<ObjectDisposedException>(() => puffer.GetSpan(1));
    }

    [Test]
    public void Emojis_zaehlen_als_ein_Zeichen_und_Riesiges_wird_abgelehnt()
    {
        string sechs = string.Concat(Enumerable.Repeat("👩‍🚀", 6));
        Assert.That(Passwortbewertung.Bewerten(sechs), Is.EqualTo(Staerke.ZuKurz));
        Assert.That(Passwortbewertung.Bewerten("İİİİİİİİİİİİ4@"), Is.Not.EqualTo(Staerke.ZuKurz));
        Assert.Throws<TresorException>(() => Schluesselableitung.PasswortZuBytes(new string('a', 5000)));
    }

    [Test]
    public void Verdecktes_bleibt_beim_Vorlagenabgleich_verdeckt()
    {
        using var tresor = NeuerTresor();
        var v = tresor.Verwaltung;
        var vorlage = v.VorlageAnlegen("Test", [new VorlagenFeld("A", Feldtyp.Text, true), new VorlagenFeld("B", Feldtyp.Text, true), new VorlagenFeld("C", Feldtyp.Text, false)]);
        var s = v.SchubladeAnlegen(v.Dokument.Wurzel.Id, "S", vorlage);
        s.Felder[0].Wert = "geheim";
        v.VorlageAendern(vorlage.Id, "Test", [.. vorlage.Felder.Select(f => f with { Sensibel = !f.Sensibel })]);
        Assert.That(s.Felder.Select(f => f.Sensibel), Is.EqualTo(new[] { true, false, true }), "ausgefüllt bleibt verdeckt, leer folgt der Vorlage");
    }

    [Test]
    public void Extrem_verschachtelter_Inhalt_wird_abgelehnt()
    {
        string kern = "{\"Name\":\"x\"}";
        for (int i = 0; i < 5000; i++) kern = "{\"Name\":\"x\",\"Unterverzeichnisse\":[" + kern + "]}";
        Assert.Throws<TresorBeschaedigtException>(() => DokumentSerialisierung.Lesen(Encoding.UTF8.GetBytes("{\"Schema\":3,\"Wurzel\":" + kern + "}")));
    }
}
