using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Input;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Ylkm.Core;
using Ylkm.Core.Modell;
using Ylkm.Core.Speicherung;
using Ylkm.UI.ViewModels;

namespace Ylkm.UI.Tests;

public class ErweiterungTests : OberflaechenTest
{
    private SchubladeViewModel Schublade => Tresor.Schublade!;
    private string Titel => string.Concat(Fenster.GetVisualDescendants().OfType<TextBlock>()
        .Single(t => t.Name == "AuswahlName" && t.IsEffectivelyVisible).Inlines!.OfType<Avalonia.Controls.Documents.Run>().Select(r => r.Text));

    private FeldEntwurf Entwurf(string bezeichnung) => Schublade.Entwuerfe.Single(f => f.Bezeichnung == bezeichnung);

    [SetUp]
    public void Hell() => Application.Current!.RequestedThemeVariant = ThemeVariant.Light;

    private void Waehlen(string name)
    {
        Tresor.Auswahl = name.Length == 0 ? null : Knoten(name);
        Warten();
    }

    [AvaloniaTest]
    public void Titel_nennt_das_uebergeordnete_Verzeichnis()
    {
        StartenMitTresor();
        Anlegen("Finanzen", true);
        Anlegen("Banken", true);
        Anlegen("Girokonto", false, "Bankverbindung");
        Klick("Speichern");
        Klick("Bearbeiten");
        Klick("Abbrechen");
        Assert.That(Titel, Is.EqualTo("Banken › Girokonto"));
        Bild("60-titel-hell");
        Application.Current!.RequestedThemeVariant = ThemeVariant.Dark;
        Bild("61-titel-dunkel");

        Waehlen("Banken");
        Tresor.UmbenennenCommand.Execute(null);
        Warten();
        Taste(Key.A, RawInputModifiers.Control);
        Tippen("Ein außergewöhnlich langer Verzeichnisname für alle Banken und Sparkassen");
        Taste(Key.Enter);
        Waehlen("Girokonto");
        Assert.That(Titel, Does.StartWith("Ein außergewöhnlich langer").And.EndWith("… › Girokonto"));
        Bild("62-titel-lang");

        Waehlen("");
        Anlegen("Ohne Verzeichnis", false);
        Klick("Abbrechen");
        Assert.That(Titel, Is.EqualTo("Ohne Verzeichnis"));
    }

    [AvaloniaTest]
    public void Suche_mit_der_Tastatur()
    {
        StartenMitTresor();
        Anlegen("Finanzen", true);
        Anlegen("Girokonto", false, "Bankverbindung");
        Schublade.Entwuerfe[0].Wert = "Sparkasse";
        Schublade.Entwuerfe[6].Wert = "4711";
        Klick("Speichern");
        Waehlen("");
        Anlegen("Sparbuch", false);
        Klick("Abbrechen");
        Knoten("Finanzen").IstAufgeklappt = false;

        Taste(Key.F, RawInputModifiers.Control);
        Tippen("spar");
        Assert.That(Tresor.Treffer.Select(t => t.Name), Is.EqualTo(new[] { "Sparbuch", "Girokonto" }));
        Bild("63-suche");
        Taste(Key.Down);
        Taste(Key.Down);
        Assert.That(Tresor.Auswahl!.Name, Is.EqualTo("Girokonto"));
        Taste(Key.Escape);
        Assert.That(Tresor.HatSuche, Is.False);
        Assert.That(Tresor.Auswahl!.Name, Is.EqualTo("Girokonto"));
        Assert.That(Knoten("Finanzen").IstAufgeklappt, Is.True);

        Taste(Key.F, RawInputModifiers.Control);
        Tippen("4711");
        Assert.That(Tresor.Treffer, Is.Empty);
        Klick("Sperren");
        Assert.That(Haupt.Inhalt, Is.InstanceOf<StartViewModel>());
    }

    [AvaloniaTest]
    public void Suche_fragt_bei_ungespeicherten_Aenderungen()
    {
        StartenMitTresor();
        Anlegen("Alpha", false);
        Klick("Abbrechen");
        Anlegen("Beta", false, "Account-Login");
        Schublade.Entwuerfe[1].Wert = "halb fertig";
        Taste(Key.F, RawInputModifiers.Control);
        Tippen("alpha");
        var ort = Fenster.GetVisualDescendants().OfType<ListBoxItem>().Single(i => i.IsEffectivelyVisible).TranslatePoint(new Point(40, 10), Fenster)!.Value;
        Fenster.MouseDown(ort, MouseButton.Left);
        Fenster.MouseUp(ort, MouseButton.Left);
        Warten();
        Assert.That(Haupt.Dialog, Is.InstanceOf<UngespeichertDialog>());
        Klick("Weiter bearbeiten");
        Assert.That(Tresor.Auswahl!.Name, Is.EqualTo("Beta"));
        Assert.That(Tresor.GewaehlterTreffer, Is.Null);
        Assert.That(Schublade.Entwuerfe[1].Wert, Is.EqualTo("halb fertig"));
    }

    [AvaloniaTest]
    public void Passwort_erzeugen_und_uebernehmen()
    {
        StartenMitTresor();
        Anlegen("Konto", false, "Account-Login");
        var feld = Schublade.Entwuerfe.Single(e => e.Typ.Typ == Feldtyp.Passwort);
        Assert.That(Schublade.Entwuerfe.Count(e => e.KannErzeugen), Is.EqualTo(1));
        Klick("Erzeugen …");
        var dialog = (GeneratorDialog)Haupt.Dialog!;
        Assert.That(dialog.Vorschau, Has.Length.EqualTo(20));
        Bild("64-generator");
        dialog.Laenge = 32;
        string vorher = dialog.Vorschau;
        Assert.That(vorher, Has.Length.EqualTo(32));
        Klick("Neu erzeugen");
        Assert.That(dialog.Vorschau, Is.Not.EqualTo(vorher));
        dialog.Kleinbuchstaben = dialog.Grossbuchstaben = dialog.Sonderzeichen = dialog.Ziffern = false;
        Assert.That(dialog.UebernehmenCommand.CanExecute(null), Is.False);
        dialog.Kleinbuchstaben = true;
        string neu = dialog.Vorschau;
        Klick("Übernehmen");
        Assert.That(feld.Wert, Is.EqualTo(neu));
        Klick("Speichern");
        Assert.That(Schublade.Felder[3].Anzeige, Is.EqualTo(FeldViewModel.Verdeckt));
    }

    [AvaloniaTest]
    public void Vorlage_bearbeiten_aktualisiert_die_Schubladen()
    {
        StartenMitTresor();
        Haupt.VorlagenCommand.Execute(null);
        Warten();
        Klick("+ Neue Vorlage");
        var neu = (VorlageBearbeitenDialog)Haupt.Dialog!;
        neu.Name = "Router";
        neu.Felder[0].Bezeichnung = "Modell";
        Klick("+ Feld hinzufügen");
        Klick("Speichern");
        Assert.That(neu.Fehler, Does.Contain("Bezeichnung"));
        neu.Felder[1].Bezeichnung = "Nutzer";
        Klick("Speichern");
        Klick("Schließen");

        Anlegen("Keller", false, "Router");
        Schublade.Entwuerfe[0].Wert = "FB7590";
        Schublade.Entwuerfe[1].Wert = "admin";
        Klick("Speichern");
        Waehlen("");
        Anlegen("Büro", false, "Router");
        Klick("Abbrechen");
        int backups = new DateiSpeicher(Pfad).Backups().Count;

        Haupt.VorlagenCommand.Execute(null);
        Warten();
        Bild("65-vorlagen");
        ((VorlagenDialog)Haupt.Dialog!).BearbeitenCommand.Execute(((VorlagenDialog)Haupt.Dialog!).Eintraege[^1]);
        Warten();
        var dialog = (VorlageBearbeitenDialog)Haupt.Dialog!;
        dialog.Felder[0].Bezeichnung = "Gerät";
        dialog.Felder[1].EntfernenCommand.Execute(null);
        Klick("+ Feld hinzufügen");
        dialog.Felder[1].Bezeichnung = "WLAN-Schlüssel";
        dialog.Felder[1].Typ = new FeldtypWahl(Feldtyp.Passwort);
        Assert.That(dialog.Felder[1].Sensibel, Is.True);
        Bild("66-vorlage-bearbeiten");
        Klick("Speichern");
        Assert.That(((FrageDialog)Haupt.Dialog!).Text, Does.StartWith("2 Tresorschubladen werden").And.Contain("Ein aus der Vorlage entferntes Feld"));
        Bild("67-anpassen");
        Klick("Anpassen");
        Klick("Schließen");
        Assert.That(new DateiSpeicher(Pfad).Backups(), Has.Count.EqualTo(backups + 1));
        Assert.That(Schublade.Felder.Select(f => f.Bezeichnung), Is.EqualTo(new[] { "Gerät", "WLAN-Schlüssel" })); // offene Ansicht ist aktuell

        using var sitzung = TresorSitzung.Oeffnen(new DateiSpeicher(Pfad), Passwort);
        var keller = sitzung.Verwaltung.Dokument.Wurzel.Schubladen[0];
        Assert.That(keller.Felder.Select(f => $"{f.Bezeichnung}={f.Wert}"), Is.EqualTo(new[] { "Gerät=FB7590", "WLAN-Schlüssel=", "Nutzer=admin" }));
    }

    [AvaloniaTest]
    public void Vorlage_wechseln_mitten_im_Bearbeiten()
    {
        StartenMitTresor();
        Anlegen("Konto", false, "Bankverbindung");
        Entwurf("Bank").Wert = "Sparkasse";
        Entwurf("Kontoinhaber").Wert = "Max Muster";
        Entwurf("Online-Banking").Wert = "bank.example";
        Entwurf("PIN").Wert = "4711";
        Klick("Vorlage wechseln …");
        var dialog = (VorlageWechselnDialog)Haupt.Dialog!;
        Assert.That(dialog.Vorlagen.Select(v => v.Name), Is.EqualTo(new[] { "Account-Login", "Kreditkarte" }));
        Assert.That(dialog.Zeilen.Select(z => z.Ziel.Name), Is.EqualTo(new[] { "In die Notizen", "In die Notizen", "Webadresse", "Als eigenes Feld behalten" }));
        Assert.That(dialog.Zeilen[3].Inhalt, Is.EqualTo(FeldViewModel.Verdeckt));
        Assert.That(dialog.Zeilen[3].Ziele.Select(z => z.Name), Has.None.EqualTo("In die Notizen"));
        Bild("70-wechseln-hell");

        // Doppelt belegen ist nicht möglich
        dialog.Zeilen[0].Ziel = dialog.Zeilen[0].Ziele.Single(z => z.Name == "Webadresse");
        Assert.That(dialog.BestaetigenCommand.CanExecute(null), Is.False);
        Application.Current!.RequestedThemeVariant = ThemeVariant.Dark;
        Bild("71-wechseln-doppelt");
        dialog.Zeilen[0].Ziel = dialog.Zeilen[0].Ziele.Single(z => z.Name == "In die Notizen");
        dialog.Zeilen[1].Ziel = dialog.Zeilen[1].Ziele.Single(z => z.Name == "Benutzername");
        Klick("Übernehmen");
        Bild("72-gewechselt");
        Assert.That(Schublade.NotizenEntwurf, Is.EqualTo("Bank: Sparkasse"));
        Klick("Speichern");
        Assert.That(Haupt.Dialog, Is.Null); // behaltene Felder gelten nicht als neu
        Assert.That(Schublade.Felder.Select(f => $"{f.Bezeichnung}={f.Anzeige}"),
            Is.EqualTo(new[] { "Webadresse=https://bank.example", "Benutzername=Max Muster", "E-Mail=–", "Passwort=–", "PIN=********" }));
        Assert.That(Schublade.Angaben, Does.EndWith("Vorlage „Account-Login“"));
        Bild("73-notizen");
    }

    [AvaloniaTest]
    public void Vorlagenwechsel_aus_der_Ansicht_laesst_sich_abbrechen()
    {
        StartenMitTresor();
        Anlegen("Konto", false, "Bankverbindung");
        Entwurf("Bank").Wert = "Sparkasse";
        Klick("Speichern");
        Schublade.VorlageWechselnCommand.Execute(null);
        Warten();
        Klick("Abbrechen");
        Assert.That(Schublade.IstBearbeitung, Is.False);

        Schublade.VorlageWechselnCommand.Execute(null);
        Warten();
        Klick("Übernehmen");
        Assert.That(Schublade.IstBearbeitung, Is.True);
        Klick("Abbrechen");
        Klick("Verwerfen");
        Assert.That(Schublade.Felder[0].Anzeige, Is.EqualTo("Sparkasse"));
        Assert.That(Schublade.Angaben, Does.EndWith("Vorlage „Bankverbindung“"));
    }

    [AvaloniaTest]
    public void Leer_steht_zuerst_und_ist_vorgewaehlt()
    {
        StartenMitTresor();
        Taste(Key.N, RawInputModifiers.Control);
        var dialog = (NameDialog)Haupt.Dialog!;
        Assert.That(dialog.Vorlagen!.Select(v => v.Name), Is.EqualTo(new[] { "Leer", "Account-Login", "Bankverbindung", "Kreditkarte" }));
        Assert.That(dialog.Vorlage!.Name, Is.EqualTo("Leer"));
    }

    [AvaloniaTest]
    public void Webadresse_wird_beim_Verlassen_des_Feldes_ergaenzt()
    {
        StartenMitTresor();
        Anlegen("Shop", false, "Account-Login"); // Der Fokus steht im Inhalt der Webadresse
        Tippen("domain.de");
        Assert.That(Entwurf("Webadresse").Hinweis, Is.Null);
        Taste(Key.Tab);
        Assert.That(Entwurf("Webadresse").Wert, Is.EqualTo("https://domain.de"));
        Entwurf("Webadresse").Wert = "andere.de"; // ohne Verlassen direkt speichern
        Taste(Key.S, RawInputModifiers.Control);
        Assert.That(Schublade.Felder[0].Anzeige, Is.EqualTo("https://andere.de"));
    }

    [AvaloniaTest]
    public void Schublade_und_Vorlage_kopieren()
    {
        StartenMitTresor();
        Anlegen("OnlineShop", false, "Account-Login");
        Entwurf("Benutzername").Wert = "max";
        Klick("Speichern");
        Tresor.KopierenCommand.Execute(null);
        Warten();
        Assert.That(Tresor.Auswahl!.Name, Is.EqualTo("OnlineShop_01"));
        Assert.That(Schublade.Felder[1].Anzeige, Is.EqualTo("max"));
        var ort = Zeile("OnlineShop");
        Fenster.MouseDown(ort, MouseButton.Right);
        Fenster.MouseUp(ort, MouseButton.Right);
        Warten();
        Bild("74-kopieren");
        Taste(Key.Escape);
        ort = Zeile("OnlineShop");
        Fenster.MouseDown(ort, MouseButton.Left);
        Fenster.MouseUp(ort, MouseButton.Left);
        Warten();
        Taste(Key.D, RawInputModifiers.Control);
        Assert.That(BaumAlsText(), Is.EqualTo("OnlineShop OnlineShop_01 OnlineShop_02"));

        Haupt.VorlagenCommand.Execute(null);
        Warten();
        ((VorlagenDialog)Haupt.Dialog!).KopierenCommand.Execute(((VorlagenDialog)Haupt.Dialog!).Eintraege[0]);
        Warten();
        Assert.That(Tresor.Vorlagen.Select(v => v.Name), Is.EqualTo(new[] { "Account-Login", "Account-Login_01", "Bankverbindung", "Kreditkarte" }));
        Bild("75-vorlagen");
    }

    [AvaloniaTest]
    public void Neue_Felder_werden_fuer_die_Vorlage_angeboten()
    {
        StartenMitTresor();
        Anlegen("Erste", false, "Account-Login");
        Klick("Speichern");
        Anlegen("Zweite", false, "Account-Login");
        Klick("+ Feld hinzufügen");
        Tippen("Kundennummer");
        Klick("Speichern");
        Assert.That(((FrageDialog)Haupt.Dialog!).Text, Does.Contain("„Kundennummer“").And.Contain("„Account-Login“").And.Contain("1 weiteren Tresorschublade"));
        Bild("76-vorlage-erweitern");
        Klick("In Vorlage übernehmen");
        Waehlen("Erste");
        Assert.That(Schublade.Felder.Select(f => f.Bezeichnung), Has.Member("Kundennummer"));

        Klick("Bearbeiten");
        Entwurf("Kundennummer").Wert = "17"; // nur ausgefüllt, nichts neu
        Klick("Speichern");
        Assert.That(Haupt.Dialog, Is.Null);
        Klick("Bearbeiten");
        Klick("+ Feld hinzufügen");
        Tippen("Nur hier");
        Klick("Speichern");
        Klick("Nur in dieser Schublade");
        Assert.That(Tresor.Vorlagen[0].Felder.Select(f => f.Bezeichnung), Has.None.EqualTo("Nur hier"));
        Klick("Bearbeiten");
        Entwurf("Nur hier").Wert = "x";
        Klick("Speichern");
        Assert.That(Haupt.Dialog, Is.Null); // fragt nicht jedes Mal erneut
    }
}
