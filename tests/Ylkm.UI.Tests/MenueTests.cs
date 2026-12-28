using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Ylkm.Core;
using Ylkm.Core.Speicherung;
using Ylkm.UI.Dienste;
using Ylkm.UI.ViewModels;

namespace Ylkm.UI.Tests;

public class MenueTests : OberflaechenTest
{
    [SetUp]
    public void Hell() => Avalonia.Application.Current!.RequestedThemeVariant = ThemeVariant.Light;

    private MenuItem Eintrag(params string[] weg)
    {
        ItemsControl ort = Fenster.GetVisualDescendants().OfType<Menu>().Single();
        foreach (string name in weg) ort = ort.Items.OfType<MenuItem>().Single(m => m.Header as string == name);
        return (MenuItem)ort;
    }

    private void Mausklick(Control ziel)
    {
        var ort = ziel.TranslatePoint(new(20, ziel.Bounds.Height / 2), Fenster)!.Value;
        Fenster.MouseMove(ort);
        Fenster.MouseDown(ort, MouseButton.Left);
        Fenster.MouseUp(ort, MouseButton.Left);
        Warten();
    }

    [AvaloniaTest]
    public void Erscheinung_umschalten_und_merken()
    {
        StartenMitTresor();
        Mausklick(Eintrag("_Datei"));
        Bild("30-menue-datei");
        Taste(Key.Escape);
        Taste(Key.Escape);
        Mausklick(Eintrag("_Einstellungen"));
        Mausklick(Eintrag("_Einstellungen", "Erscheinung"));
        Bild("31-menue-erscheinung");
        Mausklick(Eintrag("_Einstellungen", "Erscheinung", "Dunkel"));
        Assert.That(Fenster.ActualThemeVariant, Is.EqualTo(ThemeVariant.Dark));
        Assert.That(Haupt.Erscheinung, Is.EqualTo(Erscheinung.Dunkel));
        Assert.That(Einstellungen.Laden(Path.Combine(Ordner, "einstellungen.json")).Erscheinung, Is.EqualTo(Erscheinung.Dunkel));
        Mausklick(Eintrag("_Einstellungen"));
        Mausklick(Eintrag("_Einstellungen", "Erscheinung"));
        Assert.That(Eintrag("_Einstellungen", "Erscheinung", "Dunkel").IsChecked, Is.True);
        Assert.That(Eintrag("_Einstellungen", "Erscheinung", "Hell").IsChecked, Is.False);
        Bild("32-menue-dunkel");
        Mausklick(Eintrag("_Einstellungen", "Erscheinung", "Hell"));
        Assert.That(Fenster.ActualThemeVariant, Is.EqualTo(ThemeVariant.Light));
    }

    [AvaloniaTest]
    public void Anderen_Tresor_oeffnen_sperrt_den_bisherigen()
    {
        string zweiter = Path.Combine(Ordner, "Zwei.ylkm");
        TresorSitzung.Erstellen(new DateiSpeicher(zweiter), Passwort).Dispose();
        StartenMitTresor();
        var bisher = Tresor;
        Taste(Key.O, RawInputModifiers.Control); // Abbruch in der Dateiauswahl
        Assert.That(Haupt.Inhalt, Is.SameAs(bisher));
        Dateien.Pfad = zweiter;
        Taste(Key.O, RawInputModifiers.Control);
        Assert.That(bisher.IstGesperrt, Is.True);
        Assert.That(((StartViewModel)Haupt.Inhalt).Pfad, Is.EqualTo(zweiter));
        Tippen(Passwort);
        Taste(Key.Enter);
        WartenBis(() => Haupt.Inhalt is TresorViewModel { Tresorname: "Zwei" });
    }

    [AvaloniaTest]
    public void Masterpasswort_aendern()
    {
        const string neu = "neu-Bk5!wQ8#rT1z";
        StartenMitTresor();
        Haupt.MasterpasswortAendernCommand.Execute(null);
        Warten();
        var dialog = (PasswortDialog)Haupt.Dialog!;
        (dialog.Bisher, dialog.Neu, dialog.Wiederholung) = ("falsch-falsch-1", neu, neu);
        Warten();
        Bild("33-masterpasswort");
        Klick("Ändern");
        WartenBis(() => dialog.Fehler is not null);
        dialog.Bisher = Passwort;
        Warten();
        Klick("Ändern");
        WartenBis(() => dialog.Geaendert);
        Klick("OK");
        Assert.Throws<FalschesMasterpasswortException>(() => TresorSitzung.Oeffnen(new DateiSpeicher(Pfad), Passwort));
        TresorSitzung.Oeffnen(new DateiSpeicher(Pfad), neu).Dispose();
        Anlegen("Danach", true);
        Assert.That(Tresor.HatSpeicherfehler, Is.False);
    }

    [AvaloniaTest]
    public void Untaetigkeit_sperrt_und_sichert_die_angefangene_Bearbeitung()
    {
        var uhr = new Uhr();
        Zeiten = new Zeiten { Uhr = uhr, Sperrpruefung = TimeSpan.FromMilliseconds(50) };
        StartenMitTresor();
        Anlegen("Router", false, "Account-Login");
        Tresor.Schublade!.Entwuerfe[3].Wert = "altes-Passwort";
        Klick("Speichern");
        Klick("Bearbeiten");
        Tresor.Schublade!.Entwuerfe[3].Wert = "halb getip";
        Tresor.Schublade.Entwuerfe[0].Bezeichnung = "";
        var tresor = Tresor;

        uhr.Jetzt += TimeSpan.FromMinutes(4);
        Fenster.MouseMove(new(700, 400)); // Bewegung verlängert die Frist
        uhr.Jetzt += TimeSpan.FromMinutes(4);
        Verstreichen(200);
        Warten();
        Assert.That(tresor.IstGesperrt, Is.False);

        Haupt.VorlagenCommand.Execute(null); // auch ein offener Dialog hält die Sperre nicht auf
        Warten();
        uhr.Jetzt += TimeSpan.FromMinutes(5);
        WartenBis(() => Haupt.Inhalt is StartViewModel);
        Assert.That(tresor.IstGesperrt, Is.True);
        Assert.That(Haupt.Dialog, Is.Null);
        Assert.That(((StartViewModel)Haupt.Inhalt).Hinweis, Does.Contain("Entwurf").And.Not.Contain("Router"));
        Bild("34-automatisch-gesperrt");

        using var sitzung = TresorSitzung.Oeffnen(new DateiSpeicher(Pfad), Passwort);
        var schubladen = sitzung.Verwaltung.Dokument.Wurzel.Schubladen;
        Assert.That(schubladen.Select(s => s.Name), Is.EqualTo(new[] { "Router", "Router (nicht gespeicherter Entwurf)" }));
        Assert.That(schubladen[0].Felder[3].Wert, Is.EqualTo("altes-Passwort"));
        Assert.That(schubladen[1].Felder[3].Wert, Is.EqualTo("halb getip"));
    }

    [AvaloniaTest]
    public void Sperrzeit_laesst_sich_einstellen()
    {
        var uhr = new Uhr();
        Zeiten = new Zeiten { Uhr = uhr, Sperrpruefung = TimeSpan.FromMilliseconds(50) };
        StartenMitTresor();
        Haupt.SperrzeitWaehlenCommand.Execute(15);
        Haupt.EingabeMelden();
        uhr.Jetzt += TimeSpan.FromMinutes(14);
        Haupt.UntaetigkeitPruefen();
        Assert.That(Haupt.HatTresor, Is.True);
        uhr.Jetzt += TimeSpan.FromMinutes(1);
        Haupt.UntaetigkeitPruefen();
        Assert.That(Haupt.HatTresor, Is.False);
        Assert.That(Einstellungen.Laden(Path.Combine(Ordner, "einstellungen.json")).SperreNachMinuten, Is.EqualTo(15));
    }

    private sealed class Uhr : TimeProvider
    {
        public TimeSpan Jetzt { get; set; } = TimeSpan.FromHours(1);
        public override long TimestampFrequency => TimeSpan.TicksPerSecond;
        public override long GetTimestamp() => Jetzt.Ticks;
    }
}
