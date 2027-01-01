using Ylkm.Core.Krypto;
using Ylkm.Core.Speicherung;

namespace Ylkm.Core.Tests;

/// <summary>Android: eine einzelne freigegebene Datei, die sich nur überschreiben lässt.</summary>
public class DokumentspeicherTests
{
    private const string Passwort = "ein langes Passwort";
    private string _ordner = "";
    private Datei _datei = null!;

    private sealed class Datei : IDokument
    {
        public byte[]? Inhalt = [];
        /// <summary>Bricht das nächste Überschreiben nach so vielen Bytes ab.</summary>
        public int? AbbruchNach;
        /// <summary>Kürzt vorher nicht, der Rest des alten Inhalts bleibt also stehen.</summary>
        public bool OhneKuerzen;
        public string Name => "Mein: Tresor.ylkm";
        public long? Laenge => Inhalt?.Length;
        public byte[] Lesen() => [.. Inhalt ?? throw new FileNotFoundException()];
        public void Ueberschreiben(ReadOnlySpan<byte> neu)
        {
            if (AbbruchNach is { } n)
            {
                AbbruchNach = null;
                Inhalt = [.. neu[..n], .. OhneKuerzen ? Inhalt!.Skip(n) : []];
                throw new IOException("abgebrochen");
            }
            Inhalt = neu.ToArray();
        }
    }

    [SetUp]
    public void Neu() => (_ordner, _datei) = (Directory.CreateTempSubdirectory("dokument").FullName, new Datei());

    [TearDown]
    public void Weg() => Directory.Delete(_ordner, true);

    private Dokumentspeicher Speicher() => new(_datei, "content://x/1", _ordner);
    private TresorSitzung Erstellen() => TresorSitzung.ErstellenOhneStaerkepruefung(Speicher(), Passwort, new KdfParameter(1024, 1, 1));
    private static void Anlegen(TresorSitzung s, string name) => s.Verwaltung.SchubladeAnlegen(s.Verwaltung.Dokument.Wurzel.Id, name);
    private string Inhalt()
    {
        using var s = TresorSitzung.Oeffnen(Speicher(), Passwort);
        return string.Join(" ", s.Verwaltung.Dokument.Wurzel.Schubladen.Select(x => x.Name));
    }

    [Test]
    public void Anlegen_speichern_und_Backups()
    {
        using (var s = Erstellen())
        {
            Assert.That(Speicher().Vorhanden, Is.True);
            for (int i = 0; i < 13; i++)
            {
                Anlegen(s, $"S{i}");
                s.Speichern(mitBackup: true);
            }
        }
        Assert.That(Inhalt(), Does.EndWith("S12"));
        var backups = Speicher().Backups();
        Assert.That(backups, Has.Count.EqualTo(10));
        Assert.That(DateiSpeicher.BackupZerlegen(backups[0])!.Value.Name, Is.EqualTo("Mein_ Tresor"));

        // Ein Backup lässt sich als neue Datei wieder öffnen
        var alt = new Datei { Inhalt = File.ReadAllBytes(backups[0]) };
        using var sitzung = TresorSitzung.Oeffnen(new Dokumentspeicher(alt, "content://x/2", _ordner), Passwort);
        Assert.That(sitzung.Verwaltung.Dokument.Wurzel.Schubladen, Has.Count.EqualTo(12));
        Assert.That(new Dokumentspeicher(alt, "content://x/2", _ordner).Backups(), Is.Empty, "eigene Backups je Datei");
    }

    [Test]
    public void Abbruch_beim_Schreiben_zerstoert_nichts([Values(0, 1, 60, 300)] int nach, [Values] bool ohneKuerzen)
    {
        using (var s = Erstellen())
        {
            Anlegen(s, "A");
            s.Speichern();
            Anlegen(s, "B");
            (_datei.AbbruchNach, _datei.OhneKuerzen) = (nach, ohneKuerzen);
            Assert.Throws<IOException>(() => s.Speichern());
        } // die App wird beendet
        Assert.That(Inhalt(), Is.EqualTo("A B"));
        Assert.That(Inhalt(), Is.EqualTo("A B"), "und steht jetzt auch in der Datei");
    }

    [Test]
    public void Nach_einem_Fehler_gelingt_erneutes_Speichern_ohne_falschen_Konflikt([Values(0, 200)] int nach)
    {
        using (var s = Erstellen())
        {
            Anlegen(s, "A");
            _datei.AbbruchNach = nach;
            Assert.Throws<IOException>(() => s.Speichern());
            Anlegen(s, "B");
            s.Speichern();
        }
        Assert.That(Inhalt(), Is.EqualTo("A B"));
    }

    [Test]
    public void Fremde_Aenderung_wird_gemeldet_und_nie_ueberschrieben()
    {
        using var s = Erstellen();
        byte[] anfang = _datei.Inhalt!;
        using (var anderes = TresorSitzung.Oeffnen(Speicher(), Passwort))
        {
            Anlegen(anderes, "PC");
            anderes.Speichern();
        }
        byte[] vomPc = _datei.Inhalt!;
        Anlegen(s, "Handy");
        Assert.Throws<TresorKonfliktException>(() => s.Speichern());

        // Abgebrochenes Speichern, danach kopiert jemand den Stand vom PC darüber
        _datei.Inhalt = anfang;
        _datei.AbbruchNach = 0;
        Assert.Throws<IOException>(() => s.Speichern());
        _datei.Inhalt = vomPc;
        Assert.That(Inhalt(), Is.EqualTo("PC"));
        Assert.That(Speicher().Backups(), Is.Not.Empty, "der Stand vom Handy bleibt als Backup");
    }

    [Test]
    public void Entzogener_Zugriff_ist_ein_verstaendlicher_Fehler()
    {
        using var s = Erstellen();
        _datei.Inhalt = null;
        Assert.That(Speicher().Vorhanden, Is.False);
        Assert.Throws<FileNotFoundException>(() => Speicher().Lesen());
    }
}
