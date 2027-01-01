using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.NUnit;
using Avalonia.Input;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Ylkm.Austausch;
using Ylkm.Core.Modell;
using Ylkm.UI.ViewModels;

namespace Ylkm.UI.Tests;

public class AustauschTests : OberflaechenTest
{
    [SetUp]
    public void Vorbereiten()
    {
        Application.Current!.RequestedThemeVariant = ThemeVariant.Light;
        Geoeffnet.Clear();
    }

    private T Finden<T>(string name) where T : Control => Fenster.GetVisualDescendants().OfType<T>().Single(c => c.Name == name);

    private void MitGiro()
    {
        StartenMitTresor();
        Anlegen("Giro", false, "Bankverbindung");
        Tresor.Schublade!.Entwuerfe.Single(e => e.Bezeichnung == "PIN").Wert = "0815";
        Klick("Speichern");
    }

    private void ExportBisPasswort(Austauschformat format)
    {
        Haupt.ExportierenCommand.Execute(format);
        Warten();
        Assert.That(((FrageDialog)Haupt.Dialog!).Text, Does.StartWith("Achtung! Die Tresordaten werden in eine unverschlüsselte Datei kopiert."));
        Klick("Ja");
        Assert.That(Haupt.Dialog, Is.InstanceOf<BestaetigungDialog>());
    }

    [AvaloniaTest]
    public void Export_nur_nach_Warnung_und_richtigem_Masterpasswort()
    {
        MitGiro();
        Dateien.Austauschpfad = Path.Combine(Ordner, "Aus.xml");
        Haupt.ExportierenCommand.Execute(Austauschformat.Xml);
        Warten();
        Bild("A1-warnung");
        Klick("Nein");
        Assert.That(Haupt.Dialog, Is.Null);

        ExportBisPasswort(Austauschformat.Xml);
        Tippen("falsches Passwort");
        Klick("Weiter");
        WartenBis(() => ((BestaetigungDialog)Haupt.Dialog!).Fehler is not null);
        Bild("A2-passwort");
        Assert.That(File.Exists(Dateien.Austauschpfad), Is.False);
        Klick("Abbrechen");
        Assert.That(File.Exists(Dateien.Austauschpfad), Is.False);

        foreach (var format in Enum.GetValues<Austauschformat>())
        {
            ExportBisPasswort(format);
            Tippen(Passwort);
            Klick("Weiter");
            WartenBis(() => Haupt.Dialog is FrageDialog { Titel: "Export abgeschlossen" });
            Assert.That(File.ReadAllText(Path.ChangeExtension(Dateien.Austauschpfad, format.ToString().ToLowerInvariant())), Does.Contain("0815").And.Contain("Giro"));
            Klick("OK");
        }
        Assert.That(Directory.GetFiles(Ordner, "Aus.*"), Has.Length.EqualTo(3));
    }

    [AvaloniaTest]
    public void Sperre_waehrend_der_Abfrage_verhindert_den_Export()
    {
        MitGiro();
        Dateien.Austauschpfad = Path.Combine(Ordner, "Aus.xml");
        ExportBisPasswort(Austauschformat.Xml);
        Haupt.SofortSperren();
        Warten();
        Assert.That(Haupt.Inhalt, Is.InstanceOf<StartViewModel>());
        Assert.That((Haupt.Dialog, File.Exists(Dateien.Austauschpfad)), Is.EqualTo(((DialogViewModel?)null, false)));
    }

    [AvaloniaTest]
    public void Csv_importieren_mit_Zuordnung()
    {
        MitGiro();
        Dateien.Austauschpfad = Path.Combine(Ordner, "keepass.csv");
        File.WriteAllText(Dateien.Austauschpfad, "Group,Title,Username,Password,URL,Notes,Sicherheitsfrage\nRoot/Mail,Post,max,geheim,post.example,Hallo,Hund\nRoot,Router,admin,pw2,,,\n");
        Haupt.ImportierenCommand.Execute(null);
        WartenBis(() => Haupt.Dialog is ImportDialog);
        var dialog = (ImportDialog)Haupt.Dialog!;
        Assert.That(dialog.Spalten.Select(s => s.Art.Art), Is.EqualTo(new[] { Spaltenart.Verzeichnis, Spaltenart.Name, Spaltenart.Feld, Spaltenart.Feld, Spaltenart.Feld, Spaltenart.Notizen, Spaltenart.Feld }));
        Assert.That(dialog.Spalten[3].Beispiel, Is.EqualTo(FeldViewModel.Verdeckt));
        Assert.That((dialog.InOffenen, dialog.Vorlage!.Name), Is.EqualTo((true, "Account-Login")));
        Bild("A3-import-csv");
        dialog.Spalten[5].Art = SpaltenartWahl.Alle.Single(a => a.Art == Spaltenart.Name);
        Assert.That(dialog.ImportierenCommand.CanExecute(null), Is.False);
        Bild("A4-import-fehler");
        dialog.Spalten[5].Art = SpaltenartWahl.Alle.Single(a => a.Art == Spaltenart.Notizen);
        dialog.Spalten[6].Sensibel = true;
        Klick("Importieren");
        WartenBis(() => Haupt.Dialog is FrageDialog);
        Klick("OK");
        Assert.That(BaumAlsText(), Is.EqualTo("Import keepass[Mail[Post] Router] Giro"));
        Tresor.Auswahl = Knoten("Post");
        Warten();
        Assert.That(Tresor.Schublade!.Felder.Where(f => f.HatWert).Select(f => (f.Bezeichnung, f.Anzeige)), Is.EqualTo(new[]
            { ("Webadresse", "https://post.example"), ("Benutzername", "max"), ("Passwort", FeldViewModel.Verdeckt), ("Sicherheitsfrage", FeldViewModel.Verdeckt) }));
        Bild("A5-importiert");
    }

    [AvaloniaTest]
    public void Xml_in_neuen_Tresor_importieren()
    {
        MitGiro();
        Dateien.Austauschpfad = Path.Combine(Ordner, "Aus.xml");
        ExportBisPasswort(Austauschformat.Xml);
        Tippen(Passwort);
        Klick("Weiter");
        WartenBis(() => Haupt.Dialog is FrageDialog);
        Klick("OK");
        Klick("Sperren");
        WartenBis(() => Haupt.Inhalt is StartViewModel);

        Dateien.Pfad = Path.Combine(Ordner, "Neu.ylkm");
        Haupt.ImportierenCommand.Execute(null);
        WartenBis(() => Haupt.Dialog is ImportDialog);
        Assert.That(((ImportDialog)Haupt.Dialog!).HatTresor, Is.False);
        Application.Current!.RequestedThemeVariant = ThemeVariant.Dark;
        Bild("A6-import-neu");
        Klick("Importieren");
        WartenBis(() => Haupt.Inhalt is StartViewModel { IstNeu: true });
        var start = (StartViewModel)Haupt.Inhalt;
        (start.Passwort, start.Wiederholung, start.HinweisVerstanden) = (Passwort, Passwort, true);
        start.AnlegenCommand.Execute(null);
        WartenBis(() => Haupt.Inhalt is TresorViewModel && Haupt.Dialog is FrageDialog);
        Klick("OK");
        Assert.That((Tresor.Tresorname, BaumAlsText()), Is.EqualTo(("Neu", "Giro")));
        Assert.That(Tresor.Vorlagen, Has.Count.EqualTo(3));
    }

    [AvaloniaTest]
    public void Abgebrochener_neuer_Tresor_behaelt_keinen_Import()
    {
        MitGiro();
        Dateien.Austauschpfad = Path.Combine(Ordner, "a.csv");
        File.WriteAllText(Dateien.Austauschpfad, "Name;Passwort\nA;b\n");
        Dateien.Pfad = Path.Combine(Ordner, "Neu.ylkm");
        Haupt.ImportierenCommand.Execute(null);
        WartenBis(() => Haupt.Dialog is ImportDialog);
        ((ImportDialog)Haupt.Dialog!).InNeuen = true;
        Klick("Importieren");
        WartenBis(() => Haupt.Inhalt is StartViewModel { IstNeu: true });
        ((StartViewModel)Haupt.Inhalt).AbbrechenCommand.Execute(null);
        Warten();
        ((StartViewModel)Haupt.Inhalt).Passwort = Passwort;
        ((StartViewModel)Haupt.Inhalt).OeffnenCommand.Execute(null);
        WartenBis(() => Haupt.Inhalt is TresorViewModel);
        Assert.That(BaumAlsText(), Is.EqualTo("Giro"));
    }

    [AvaloniaTest]
    public void Unpassende_Datei_wird_verstaendlich_abgelehnt()
    {
        StartenMitTresor();
        Dateien.Austauschpfad = Path.Combine(Ordner, "eins.csv");
        File.WriteAllText(Dateien.Austauschpfad, "geheim1\ngeheim2\n");
        Haupt.ImportierenCommand.Execute(null);
        WartenBis(() => Haupt.Dialog is FrageDialog);
        Assert.That(((FrageDialog)Haupt.Dialog!).Text, Does.Contain("nur eine Spalte"));
        Bild("A7-abgelehnt");
    }

    [AvaloniaTest]
    public void Hilfe_und_Info()
    {
        Starten();
        Fenster.Focus();
        Haupt.HilfeCommand.Execute(Hilfethema.Kurzanleitung);
        Warten();
        Bild("A8-hilfe");
        var hilfe = (HilfeDialog)Haupt.Dialog!;
        Assert.That(hilfe.HatOrdner, Is.False);
        hilfe.Reiter = 1;
        Bild("A9-tasten");
        hilfe.Reiter = 2;
        Bild("B0-backup");
        Taste(Key.Escape);

        Haupt.InfoCommand.Execute(null);
        Warten();
        var info = (InfoDialog)Haupt.Dialog!;
        Bild("B1-info");
        Klick("https://github.com/BanzaiCoder/YLKM");
        Klick("ylkm@creahouse.de");
        Assert.That(Geoeffnet.Select(u => u.ToString()), Is.EqualTo(new[] { "https://github.com/BanzaiCoder/YLKM", "mailto:ylkm@creahouse.de" }));
        info.Reiter = 1;
        Warten();
        Assert.That(info.Zeilen.Select(z => z.Text), Has.Some.Contains("GNU GENERAL PUBLIC LICENSE"));
        Bild("B2-lizenz");
        info.Reiter = 2;
        Warten();
        Assert.That(info.Zeilen.Select(z => z.Text), Has.Some.Contains("Avalonia").And.Some.Contains("SIL Open Font License"));
        Assert.That(Finden<ListBox>("Lizenztext").GetVisualDescendants().OfType<ListBoxItem>().Count(), Is.LessThan(200), "nur sichtbare Zeilen");
        Application.Current!.RequestedThemeVariant = ThemeVariant.Dark;
        Bild("B3-fremd");
        info.Reiter = 3;
        Bild("B4-debug");
        foreach (string persoenlich in new[] { Environment.UserName, Environment.MachineName, Ordner })
            Assert.That(info.Debuginfo, Does.Not.Contain(persoenlich));
        Klick("In die Zwischenablage kopieren");
        Assert.That(Zwischenablage.Inhalt, Does.StartWith("Programm: Your Local Key Manager 1."));
        Taste(Key.Escape);
        Assert.That(Haupt.Dialog, Is.Null);
    }

    [AvaloniaTest]
    public void F1_und_Backupordner()
    {
        MitGiro();
        Taste(Key.F1);
        Assert.That(((HilfeDialog)Haupt.Dialog!).HatOrdner, Is.True);
        Klick("Backup-Ordner öffnen");
        Assert.That(Geoeffnet.Single().LocalPath, Does.EndWith("-Backups"));
    }
}
