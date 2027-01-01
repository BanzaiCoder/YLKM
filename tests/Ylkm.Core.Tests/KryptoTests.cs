using System.Text;
using Org.BouncyCastle.Crypto.Generators;
using Org.BouncyCastle.Crypto.Parameters;
using Ylkm.Core.Krypto;
using Ylkm.Core.Speicherung;

namespace Ylkm.Core.Tests;

public class KryptoTests : TresorTest
{
    // Mit Python (argon2-cffi und cryptography) erzeugt, also unabhängig von diesem Programm.
    private const string ReferenzDatei =
        "UFdUUkVTT1IBAAEBAAQAAAEAAAACAAAAY0ea1poJCyWCd+yPum+ZQZov+ySJgVEGV8lEzNEUjpdjR5rWmgkLJYJ37I+qHAxRLrnxs5imNWAXd+UEJf1NCFepEhIxF5XCPNFkshu/gzXSkuvhwBg1/q34vupnVo6oclvGEg0h+UVGVwgKpsrcUozJNGCcvlOp8egJKvpTWqp4HRZLZ4tmCGdeZWRTQr/979K5jqCLqU/yjKerV5D31Dkh9rRJpVPauOQm67al4GhMO8t2HOEgkGxbF8PAN7RPDtYX23s+dOXd9LgnMK1xQXYNiyE/I7fEbIWG9DI7CkBYw4WUoromDjtIz0UkHpaoYHU9Mg4CJ8BR8PQY7hotruAZ2E/4EtteH3rrhvie64M5Y4COt23KWOh7oRRn9VbeT75uhF6PYEcb/xS17tE9fiikXYjjG/8g2h2j5kDsAFasqGZ9uGUsrDgxGuOH9P3cUpbozNnwd0wC63OF/gA2A10h2QWsh4lmd07BMfACxUT7P2ts6alM8cBpsInof8mYBig13bh6w7yYUKIkFORWQjOk6tpQDJx6o5vw1LUzVTGtYLRQc3yTTDGrLX+/M5epAdXw1QOYy1ApfmqsM0nNYcP1ol76wUGYfgk7Ppy/kC4kkjnMDu0ZVcsrwpzP1Jqitan9hbToETMSrYJyYZYGGLJ+i+mDRumC3YTkYFdyx3cnhBpfPi/YSJoikjk5/NwyVs92nKV2xbYyzShtsd4azxgaoyndrvfRDlCR";

    [Test]
    public void Argon2id_entspricht_dem_Testvektor_aus_RFC_9106()
    {
        var generator = new Argon2BytesGenerator(new TaskFactory(TaskScheduler.Default));
        generator.Init(new Argon2Parameters.Builder(Argon2Parameters.Argon2id)
            .WithVersion(Argon2Parameters.Version13).WithIterations(3).WithMemoryAsKB(32).WithParallelism(4)
            .WithSalt(Gefuellt(16, 2)).WithSecret(Gefuellt(8, 3)).WithAdditional(Gefuellt(12, 4)).Build());
        byte[] ergebnis = new byte[32];
        generator.GenerateBytes(Gefuellt(32, 1), ergebnis);

        Assert.That(Convert.ToHexStringLower(ergebnis),
            Is.EqualTo("0d640df58d78766c08c037a34a8b53c9d01ef0452d75b65eb52520e96b01e659"));

        static byte[] Gefuellt(int laenge, byte wert) => [.. Enumerable.Repeat(wert, laenge)];
    }

    [Test]
    public void Schluessel_mit_Standardaufwand_entspricht_der_Referenz()
    {
        byte[] salt = [.. Enumerable.Range(0, 32).Select(i => (byte)i)];
        byte[] schluessel = Schluesselableitung.Ableiten("Straßenbahn-Ümlaut-12", salt, KdfParameter.Standard);
        Assert.That(Convert.ToHexStringLower(schluessel),
            Is.EqualTo("9d55791640e01641177a7ed257dfc1ce79618954a955f5821d37dac207dfb847"));
    }

    [Test]
    public void Datei_aus_fremder_Implementierung_laesst_sich_oeffnen()
    {
        File.WriteAllBytes(Speicher.Pfad, Convert.FromBase64String(ReferenzDatei));
        using var tresor = TresorSitzung.Oeffnen(Speicher, "Referenz-Passwort-1");
        var schublade = tresor.Verwaltung.Dokument.Wurzel.Schubladen.Single();
        Assert.That(schublade.Name, Is.EqualTo("Bäckerei-Login"));
        Assert.That(schublade.Felder.Single().Wert, Is.EqualTo("0042"));
    }

    [Test]
    public void Umlaute_im_Passwort_sind_unabhaengig_von_der_Zusammensetzung()
    {
        string zusammengesetzt = "\u00FCberall-Passwort"; // ü als ein Zeichen
        string zerlegt = "u\u0308berall-Passwort";        // u + Trema
        Assert.That(zerlegt, Is.Not.EqualTo(zusammengesetzt));
        Assert.That(Schluesselableitung.PasswortZuBytes(zerlegt),
            Is.EqualTo(Schluesselableitung.PasswortZuBytes(zusammengesetzt)));
    }

    [Test]
    public void Jedes_Speichern_nutzt_eine_neue_Nonce()
    {
        using var tresor = NeuerTresor();
        var nonces = new HashSet<string>();
        for (int i = 0; i < 20; i++)
        {
            tresor.Speichern();
            nonces.Add(Convert.ToHexString(File.ReadAllBytes(Speicher.Pfad).AsSpan(116, 44)));
        }
        Assert.That(nonces, Has.Count.EqualTo(20));
    }

    [Test]
    public void Gleiches_Passwort_ergibt_in_jedem_Tresor_einen_anderen_Salt()
    {
        using var a = NeuerTresor();
        var zweiter = new DateiSpeicher(Path.Combine(Ordner, "Zwei.ylkm"));
        using var b = TresorSitzung.ErstellenOhneStaerkepruefung(zweiter, Passwort, Schnell);
        Assert.That(File.ReadAllBytes(Speicher.Pfad)[24..56], Is.Not.EqualTo(File.ReadAllBytes(zweiter.Pfad)[24..56]));
    }

    [Test]
    public void Kein_Klartext_in_Dateien_des_Tresors()
    {
        string[] geheim = ["Verzeichnis-Klartext", "Schublade-Klartext", "Bezeichnung-Klartext", "Wert-Klartext", Passwort];
        using (var tresor = NeuerTresor())
        {
            var verzeichnis = tresor.Verwaltung.VerzeichnisAnlegen(tresor.Verwaltung.Dokument.Wurzel.Id, geheim[0]);
            var schublade = tresor.Verwaltung.SchubladeAnlegen(verzeichnis.Id, geheim[1]);
            tresor.Verwaltung.FeldHinzufuegen(schublade.Id, Modell.Feld.Neu(geheim[2], Modell.Feldtyp.Text, geheim[3]));
            tresor.Speichern();
            tresor.Speichern(fremdeAenderungUeberschreiben: true); // damit auch ein Backup mit Inhalt entsteht
        }

        string[] dateien = Directory.GetFiles(Ordner, "*", SearchOption.AllDirectories);
        Assert.That(dateien, Has.Length.EqualTo(3));
        foreach (string datei in dateien)
            foreach (string text in geheim)
                foreach (var kodierung in new[] { Encoding.UTF8, Encoding.Unicode })
                    Assert.That(File.ReadAllBytes(datei).AsSpan().IndexOf(kodierung.GetBytes(text)), Is.EqualTo(-1));
    }

    [Test]
    public void Puffer_wird_beim_Freigeben_mit_Nullen_ueberschrieben()
    {
        var puffer = new GeheimerPuffer(16);
        "geheim"u8.CopyTo(puffer.GetSpan(6));
        var speicher = puffer.GetMemory()[..6];
        Assert.That(speicher.ToArray(), Is.EqualTo("geheim"u8.ToArray()));
        puffer.Dispose();
        Assert.That(speicher.ToArray(), Is.All.Zero);
    }
}
