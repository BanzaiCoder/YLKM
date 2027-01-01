using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Ylkm.Core;
using Ylkm.Core.Modell;
using Ylkm.Core.Speicherung;
using Ylkm.UI.ViewModels;

namespace Ylkm.UI.Tests;

public class FeldTests : OberflaechenTest
{
    private SchubladeViewModel Schublade => Tresor.Schublade!;

    [SetUp]
    public void Hell() => Avalonia.Application.Current!.RequestedThemeVariant = ThemeVariant.Light;

    private FeldViewModel Feld(string bezeichnung) => Schublade.Felder.Single(f => f.Bezeichnung == bezeichnung);
    private FeldEntwurf Entwurf(string bezeichnung) => Schublade.Entwuerfe.Single(f => f.Bezeichnung == bezeichnung);
    private bool Sichtbar(string text) => Fenster.GetVisualDescendants().OfType<TextBlock>().Any(t => t.Text == text && t.IsEffectivelyVisible);

    private void MailKonto()
    {
        StartenMitTresor();
        Anlegen("Privat", true);
        Anlegen("Mailkonto", false, "Account-Login");
        Assert.That(Schublade.IstBearbeitung, Is.True);
        Entwurf("Webadresse").Wert = "https://mail.example/login";
        Entwurf("Benutzername").Wert = "max.muster";
        Entwurf("E-Mail").Wert = "max@mail.example";
        Entwurf("Passwort").Wert = "Geheim-4711-Geheim";
        Schublade.NotizenEntwurf = "Zeile 1\nZeile 2";
        Warten();
        Bild("20-bearbeiten");
        Klick("Speichern");
        Assert.That(Schublade.IstBearbeitung, Is.False);
    }

    [AvaloniaTest]
    public void Sensible_Felder_zeigen_Sternchen_bis_zum_Anklicken()
    {
        MailKonto();
        Assert.That(Sichtbar("Geheim-4711-Geheim"), Is.False);
        Assert.That(Feld("Passwort").Anzeige, Is.EqualTo("********"));
        Assert.That(Sichtbar("max.muster"), Is.True);
        Bild("21-ansicht-hell");

        var verdeckt = Fenster.GetVisualDescendants().OfType<Button>().Single(b => b.Classes.Contains("wert") && b.IsEffectivelyVisible);
        var ort = verdeckt.TranslatePoint(new(20, 10), Fenster)!.Value;
        Fenster.MouseDown(ort, MouseButton.Left);
        Fenster.MouseUp(ort, MouseButton.Left);
        Warten();
        Assert.That(Sichtbar("Geheim-4711-Geheim"), Is.True);
        Avalonia.Application.Current!.RequestedThemeVariant = ThemeVariant.Dark;
        Bild("22-aufgedeckt-dunkel");
        Fenster.MouseDown(ort, MouseButton.Left);
        Fenster.MouseUp(ort, MouseButton.Left);
        Warten();
        Assert.That(Sichtbar("Geheim-4711-Geheim"), Is.False);

        // Ein Wechsel verdeckt wieder
        Feld("Passwort").UmschaltenCommand.Execute(null);
        var mail = Tresor.Auswahl;
        Tresor.Auswahl = Knoten("Privat");
        Tresor.Auswahl = mail;
        Warten();
        Assert.That(Sichtbar("Geheim-4711-Geheim"), Is.False);
    }

    [AvaloniaTest]
    public void Aufgedecktes_und_Kopiertes_verschwindet_nach_Ablauf_der_Frist()
    {
        Zeiten = new Zeiten { AufgedecktFuer = TimeSpan.FromMilliseconds(300), ZwischenablageFuer = TimeSpan.FromMilliseconds(300) };
        MailKonto();
        Feld("Passwort").UmschaltenCommand.Execute(null);
        Feld("Passwort").KopierenCommand.Execute(null);
        Warten();
        Assert.That(Feld("Passwort").IstAufgedeckt, Is.True);
        Assert.That(Zwischenablage.Inhalt, Is.EqualTo("Geheim-4711-Geheim"));
        Bild("23-kopiert");
        WartenBis(() => Zwischenablage.Inhalt is null && !Feld("Passwort").IstAufgedeckt);

        // Nicht sensible Werte bleiben, bis die Anwendung geschlossen wird
        Feld("Benutzername").KopierenCommand.Execute(null);
        Verstreichen(500);
        Warten();
        Assert.That(Zwischenablage.Inhalt, Is.EqualTo("max.muster"));

        // Inzwischen anderswo Kopiertes wird nicht nach 30 Sekunden gelöscht
        Feld("Passwort").KopierenCommand.Execute(null);
        Zwischenablage.VonAnderemProgramm("Einkaufsliste");
        Verstreichen(500);
        Warten();
        Assert.That(Zwischenablage.Inhalt, Is.EqualTo("Einkaufsliste"));
    }

    [AvaloniaTest]
    public void Schliessen_leert_die_Zwischenablage_immer()
    {
        MailKonto();
        Feld("Benutzername").KopierenCommand.Execute(null);
        Zwischenablage.VonAnderemProgramm("Einkaufsliste");
        Klick("Sperren"); // Sperren lässt Fremdes stehen
        Assert.That(Zwischenablage.Inhalt, Is.EqualTo("Einkaufsliste"));
        Fenster.Close();
        Warten();
        Assert.That(Fenster.IsVisible, Is.False);
        Assert.That(Zwischenablage.Inhalt, Is.Null);
    }

    [AvaloniaTest]
    public void Kopieren_aus_Textfeldern_nimmt_den_geschuetzten_Weg()
    {
        MailKonto();
        Klick("Bearbeiten");
        var feld = Fenster.GetVisualDescendants().OfType<TextBox>().Single(t => t.Text == "max.muster");
        feld.Focus();
        feld.SelectAll();
        Taste(Key.C, RawInputModifiers.Control);
        Assert.That(Zwischenablage.Inhalt, Is.EqualTo("max.muster"));
        Taste(Key.X, RawInputModifiers.Control);
        Assert.That(Entwurf("Benutzername").Wert, Is.Empty);

        // Verdecktes lässt sich nicht herauskopieren
        Zwischenablage.VonAnderemProgramm("vorher");
        var geheim = Fenster.GetVisualDescendants().OfType<TextBox>().Single(t => t.Text == "Geheim-4711-Geheim");
        Assert.That(geheim.PasswordChar, Is.EqualTo('•'));
        geheim.Focus();
        geheim.SelectAll();
        Taste(Key.C, RawInputModifiers.Control);
        Assert.That(Zwischenablage.Inhalt, Is.EqualTo("vorher"));
    }

    [AvaloniaTest]
    public void Webadressen_oeffnen_nur_mit_http()
    {
        MailKonto();
        Klick("Öffnen");
        Assert.That(Geoeffnet, Is.EqualTo(new[] { new Uri("https://mail.example/login") }));
        Klick("Bearbeiten");
        Entwurf("Webadresse").Wert = "file:///C:/Windows/System32/calc.exe";
        Assert.That(Entwurf("Webadresse").Hinweis, Is.Not.Null); // nur ein Hinweis, Speichern geht
        Taste(Key.S, RawInputModifiers.Control);
        Assert.That(Schublade.IstBearbeitung, Is.False);
        Assert.That(Feld("Webadresse").KannOeffnen, Is.False);
    }

    [AvaloniaTest]
    public void Felder_frei_anlegen_sortieren_und_laden()
    {
        StartenMitTresor();
        Anlegen("Alarmanlage", false, "Leer");
        Klick("+ Feld hinzufügen");
        Tippen("Code"); // Der Fokus steht in der neuen Bezeichnung
        Assert.That(Entwurf("Code").Sensibel, Is.False);
        Entwurf("Code").Typ = new FeldtypWahl(Feldtyp.Pin);
        Assert.That(Entwurf("Code").Sensibel, Is.True);
        Entwurf("Code").Wert = "0042";
        Klick("+ Feld hinzufügen");
        Klick("Speichern");
        Assert.That(Schublade.Fehler, Does.Contain("Bezeichnung"));
        Klick("Feld ausfüllen");
        Tippen("F"); // Der Fokus steht im beanstandeten Feld
        Assert.That(Schublade.Entwuerfe[1].Bezeichnung, Is.EqualTo("F"));
        Schublade.Entwuerfe[1].Bezeichnung = "Firma";
        Schublade.Entwuerfe[1].NachObenCommand.Execute(null);
        Klick("Speichern");
        Assert.That(Schublade.Felder.Select(f => f.Bezeichnung), Is.EqualTo(new[] { "Firma", "Code" }));

        using var sitzung = TresorSitzung.Oeffnen(new DateiSpeicher(Pfad), Passwort);
        var felder = sitzung.Verwaltung.Dokument.Wurzel.Schubladen.Single().Felder;
        Assert.That((felder[1].Typ, felder[1].Wert, felder[1].Sensibel), Is.EqualTo((Feldtyp.Pin, "0042", true)));
    }

    [AvaloniaTest]
    public void Leeres_Feld_ohne_Bezeichnung_kann_beim_Speichern_entfallen()
    {
        MailKonto();
        Klick("Bearbeiten");
        Klick("+ Feld hinzufügen");
        Klick("Speichern");
        var neu = Schublade.Entwuerfe[^1];
        Assert.That(((FrageDialog)Haupt.Dialog!).Titel, Is.EqualTo("Leere Felder"));
        Assert.That(neu.IstBeanstandet, Is.True);
        Assert.That(Schublade.Entwuerfe.Count(e => e.IstBeanstandet), Is.EqualTo(1));
        Bild("40-leeres-feld");
        Klick("Feld ausfüllen");
        Bild("41-roter-rahmen");
        var rot = (ISolidColorBrush)Fenster.FindResource(Fenster.ActualThemeVariant, "Warnung")!;
        var rahmen = Fenster.GetVisualDescendants().OfType<Border>().Where(b => b.Classes.Contains("karte") && b.IsEffectivelyVisible && b.DataContext is FeldEntwurf).ToList();
        Assert.That(rahmen.Count(b => ((ISolidColorBrush)b.BorderBrush!).Color == rot.Color), Is.EqualTo(1));

        Klick("Speichern");
        Klick("Ohne leeres Feld speichern");
        Assert.That(Schublade.IstBearbeitung, Is.False);
        Assert.That(Schublade.Felder, Has.Count.EqualTo(4));
    }

    [AvaloniaTest]
    public void Ausgefuelltes_Feld_ohne_Bezeichnung_geht_nicht_verloren()
    {
        MailKonto();
        Klick("Bearbeiten");
        Entwurf("Passwort").Bezeichnung = ""; // versehentlich gelöscht
        Warten();
        Klick("+ Feld hinzufügen");
        Klick("Speichern");
        var dialog = (FrageDialog)Haupt.Dialog!;
        Assert.That(dialog.Titel, Is.EqualTo("Bezeichnung fehlt"));
        Assert.That(dialog.Text, Does.Contain("2 Felder").And.Contain("Eines davon enthält"));
        Assert.That(dialog.Abbrechen, Is.Null); // kein Speichern ohne das Feld
        Bild("42-bezeichnung-fehlt");
        Klick("Bezeichnung eintragen");
        Assert.That(Schublade.Entwuerfe, Has.Count.EqualTo(5));
        Tippen("Kennwort");
        Assert.That(Schublade.Entwuerfe[3].Bezeichnung, Is.EqualTo("Kennwort"));
        Assert.That(Schublade.Entwuerfe[3].IstBeanstandet, Is.False);
        Klick("Speichern");
        Klick("Ohne leeres Feld speichern");
        Assert.That(Schublade.Felder.Select(f => f.Bezeichnung), Is.EqualTo(new[] { "Webadresse", "Benutzername", "E-Mail", "Kennwort" }));
    }

    [AvaloniaTest]
    public void Ungespeicherte_Aenderungen_fragen_beim_Wechsel_nach()
    {
        MailKonto();
        var ziel = Zeile("Privat");
        void Anklicken() { Fenster.MouseDown(ziel, MouseButton.Left); Fenster.MouseUp(ziel, MouseButton.Left); Warten(); }

        Klick("Bearbeiten");
        Entwurf("Benutzername").Wert = "neu";
        Anklicken();
        Assert.That(Haupt.Dialog, Is.InstanceOf<UngespeichertDialog>());
        Bild("24-ungespeichert");
        Klick("Weiter bearbeiten");
        Assert.That(Tresor.Auswahl!.Name, Is.EqualTo("Mailkonto"));
        Assert.That(Entwurf("Benutzername").Wert, Is.EqualTo("neu"));

        Anklicken();
        Klick("Verwerfen");
        Assert.That(Tresor.Auswahl!.Name, Is.EqualTo("Privat"));
        Tresor.Auswahl = Knoten("Mailkonto");
        Warten();
        Assert.That(Feld("Benutzername").Anzeige, Is.EqualTo("max.muster"));

        Klick("Bearbeiten");
        Entwurf("Benutzername").Wert = "neu";
        Fenster.Close();
        Warten();
        Fenster.GetVisualDescendants().OfType<Button>().Last(b => b.Content as string == "Speichern" && b.IsEffectivelyVisible).Command!.Execute(null);
        Warten();
        Assert.That(Fenster.IsVisible, Is.False);
        using var sitzung = TresorSitzung.Oeffnen(new DateiSpeicher(Pfad), Passwort);
        Assert.That(sitzung.Verwaltung.Dokument.Wurzel.Unterverzeichnisse[0].Schubladen[0].Felder[1].Wert, Is.EqualTo("neu"));
    }

    [AvaloniaTest]
    public void Ohne_Aenderung_wird_nicht_gefragt()
    {
        MailKonto();
        Klick("Bearbeiten");
        var ziel = Zeile("Privat");
        Fenster.MouseDown(ziel, MouseButton.Left);
        Fenster.MouseUp(ziel, MouseButton.Left);
        Warten();
        Assert.That(Haupt.Dialog, Is.Null);
        Assert.That(Tresor.Auswahl!.Name, Is.EqualTo("Privat"));
    }

    [AvaloniaTest]
    public void Eigene_Vorlage_anlegen_nutzen_und_loeschen()
    {
        MailKonto();
        Schublade.AlsVorlageCommand.Execute(null);
        Warten();
        Tippen("Mein Login");
        Taste(Key.Enter);
        Anlegen("Zweites", false, "Mein Login");
        Assert.That(Schublade.Entwuerfe.Select(e => e.Wert), Is.All.Empty);
        Assert.That(Entwurf("Passwort").Sensibel, Is.True);
        Haupt.VorlagenCommand.Execute(null);
        Warten();
        Bild("25-vorlagen");
        ((VorlagenDialog)Haupt.Dialog!).LoeschenCommand.Execute(((VorlagenDialog)Haupt.Dialog!).Eintraege[^1]);
        Warten();
        Taste(Key.Escape); // erst die Rückfrage, dann den Dialog
        Assert.That(Tresor.Vorlagen, Has.Count.EqualTo(4));
        Klick("Schließen");
        Assert.That(Haupt.Dialog, Is.Null);
    }
}
