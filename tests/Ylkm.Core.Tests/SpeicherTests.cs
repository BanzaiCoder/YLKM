using Ylkm.Core.Speicherung;

namespace Ylkm.Core.Tests;

public class SpeicherTests : TresorTest
{
    [Test]
    public void Es_bleiben_genau_die_letzten_zehn_Backups()
    {
        for (byte i = 0; i <= 15; i++) Speicher.Schreiben([i], mitBackup: true);
        Assert.That(File.ReadAllBytes(Speicher.Pfad), Is.EqualTo(new byte[] { 15 }));
        Assert.That(Speicher.Backups().Select(b => (int)File.ReadAllBytes(b)[0]), Is.EqualTo(new[] { 14, 13, 12, 11, 10, 9, 8, 7, 6, 5 }));
    }

    [Test]
    public void Fremde_Dateien_im_Backup_Ordner_bleiben_unberuehrt()
    {
        Directory.CreateDirectory(Speicher.BackupOrdner);
        string fremd = Path.Combine(Speicher.BackupOrdner, "Test_meine Kopie.ylkm");
        File.WriteAllText(fremd, "x");
        for (byte i = 0; i <= 12; i++) Speicher.Schreiben([i], mitBackup: true);
        Speicher.BackupsLoeschen();
        Assert.That(Directory.GetFiles(Speicher.BackupOrdner), Is.EqualTo(new[] { fremd }));
    }

    [Test]
    public void Fehler_beim_Speichern_laesst_den_alten_Stand_unveraendert()
    {
        Speicher.Schreiben([1], mitBackup: true);
        // Eine Datei anstelle des Backup-Ordners lässt das Anlegen des Backups scheitern
        File.WriteAllText(Speicher.BackupOrdner, "");
        Assert.That(() => Speicher.Schreiben([2], mitBackup: true), Throws.InstanceOf<IOException>());
        Assert.That(File.ReadAllBytes(Speicher.Pfad), Is.EqualTo(new byte[] { 1 }));
        Assert.That(Directory.GetFiles(Ordner, "*.tmp"), Is.Empty);
    }

    [Test]
    public void Tresor_mit_frueherer_Endung_behaelt_sie_und_seine_Backups()
    {
        var alt = new DateiSpeicher(Path.Combine(Ordner, "Alt.tresor"));
        for (byte i = 0; i <= 2; i++) alt.Schreiben([i], mitBackup: true);
        Assert.That(File.Exists(alt.Pfad), Is.True);
        Assert.That(alt.Backups().Select(Path.GetExtension), Is.EqualTo(new[] { ".tresor", ".tresor" }));
    }

    [Test]
    public void Nach_dem_Umbenennen_in_ylkm_zaehlen_die_alten_Backups_weiter()
    {
        var alt = new DateiSpeicher(Path.Combine(Ordner, "Alt.tresor"));
        for (byte i = 0; i <= 8; i++) alt.Schreiben([i], mitBackup: true);
        var neu = new DateiSpeicher(Path.Combine(Ordner, "Alt.ylkm"));
        File.Move(alt.Pfad, neu.Pfad);
        for (byte i = 9; i <= 13; i++) neu.Schreiben([i], mitBackup: true);
        Assert.That(neu.Backups().Select(b => (int)File.ReadAllBytes(b)[0]), Is.EqualTo(new[] { 12, 11, 10, 9, 8, 7, 6, 5, 4, 3 }));
    }

    [Test]
    public void Gleichnamige_Tresore_mit_beiden_Endungen_loeschen_sich_keine_Backups()
    {
        var alt = new DateiSpeicher(Path.Combine(Ordner, "Test.tresor"));
        for (byte i = 0; i <= 4; i++) alt.Schreiben([i], mitBackup: true);
        for (byte i = 0; i <= 12; i++) Speicher.Schreiben([i], mitBackup: true);
        Speicher.BackupsLoeschen();
        Assert.That(alt.Backups(), Has.Count.EqualTo(4));
    }
}
