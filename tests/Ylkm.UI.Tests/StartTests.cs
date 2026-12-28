using Avalonia.Headless.NUnit;
using Avalonia.Input;
using Ylkm.UI.Dienste;
using Ylkm.UI.ViewModels;

namespace Ylkm.UI.Tests;

public class StartTests : OberflaechenTest
{
    private StartViewModel Start => (StartViewModel)Haupt.Inhalt;

    [AvaloniaTest]
    public void Neuen_Tresor_anlegen()
    {
        Starten();
        Bild("01-willkommen");
        Dateien.Pfad = Path.Combine(Ordner, "Test"); // ohne Endung
        Klick("Neuer Tresor …");
        Tippen("Passwort1234!");
        Assert.That(Start.Staerketext, Does.StartWith("Schwach"));
        Start.Passwort = Passwort;
        Start.Wiederholung = Passwort + "x";
        Warten();
        Bild("02-anlegen");
        Start.HinweisVerstanden = true;
        Assert.That(Start.AnlegenCommand.CanExecute(null), Is.False);
        Start.Wiederholung = Passwort;
        Start.HinweisVerstanden = false;
        Assert.That(Start.AnlegenCommand.CanExecute(null), Is.False);
        Start.HinweisVerstanden = true;
        Warten();
        Klick("Tresor anlegen");
        WartenBis(() => Haupt.Inhalt is TresorViewModel);
        Assert.That(File.Exists(Pfad), Is.True);
        Bild("03-leer");
    }

    [AvaloniaTest]
    public void Vorhandene_Datei_wird_beim_Anlegen_nicht_angetastet()
    {
        File.WriteAllText(Pfad, "wichtig");
        Starten();
        Dateien.Pfad = Pfad;
        Klick("Neuer Tresor …");
        Assert.That(((FrageDialog)Haupt.Dialog!).Text, Does.Contain("bereits eine Datei"));
        Klick("OK");
        Assert.That(Start.IstNeu, Is.False);
        Assert.That(File.ReadAllText(Pfad), Is.EqualTo("wichtig"));
    }

    [AvaloniaTest]
    public void Falsches_Passwort_meldet_Fehler_und_leert_das_Feld()
    {
        StartenMitTresor();
        Taste(Key.L, RawInputModifiers.Control);
        Assert.That(Haupt.Inhalt, Is.InstanceOf<StartViewModel>());
        Tippen("Ganz-falsches-Passwort");
        Taste(Key.Enter);
        WartenBis(() => Start.Fehler is not null);
        Assert.That(Start.Fehler, Is.EqualTo("Das Master-Passwort ist falsch."));
        Assert.That(Start.Passwort, Is.Empty);
        Bild("04-falsches-passwort");
        Tippen(Passwort); // Der Fokus ist wieder im Feld
        Taste(Key.Enter);
        WartenBis(() => Haupt.Inhalt is TresorViewModel);
    }

    [AvaloniaTest]
    public void Letzter_Tresor_wird_gemerkt_und_sonst_nichts()
    {
        StartenMitTresor();
        string datei = Path.Combine(Ordner, "einstellungen.json");
        Assert.That(Einstellungen.Laden(datei).LetzterTresor, Is.EqualTo(Pfad));
        Assert.That(File.ReadAllText(datei), Does.Not.Contain(Passwort));
        Assert.That(NeuesHaupt().Inhalt, Has.Property("Pfad").EqualTo(Pfad));
        File.WriteAllText(datei, "{kaputt");
        Assert.That(Einstellungen.Laden(datei).LetzterTresor, Is.Null);
    }
}
