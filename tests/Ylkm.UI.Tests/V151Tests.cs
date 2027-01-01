using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Ylkm.Core.Modell;
using Ylkm.UI.ViewModels;
using Ylkm.UI.Views;

namespace Ylkm.UI.Tests;

/// <summary>Zwölf Punkte aus den Rückmeldungen der Tester.</summary>
public class V151Tests : OberflaechenTest
{
    [TearDown]
    public void Hell() => Application.Current!.RequestedThemeVariant = ThemeVariant.Light;

    private SchubladeViewModel Schublade => Tresor.Schublade!;
    private FeldEntwurf Entwurf(string name) => Schublade.Entwuerfe.Single(e => e.Bezeichnung == name);
    private void Waehlen(string? name) { Tresor.Auswahl = name is null ? null : Knoten(name); Warten(); }
    private void Lade(string name, string? ort = null, string? vorlage = null) { Waehlen(ort); Anlegen(name, false, vorlage); Klick("Abbrechen"); }
    private void Verzeichnis(string name, string? ort = null) { Waehlen(ort); Anlegen(name, true); }
    private Point Mitte(Visual v) => v.TranslatePoint(new Point(v.Bounds.Width / 2, v.Bounds.Height / 2), Fenster)!.Value;
    private void Klicken(Point ort) { Fenster.MouseDown(ort, MouseButton.Left); Fenster.MouseUp(ort, MouseButton.Left); Warten(); }
    private void Doppelt(Point ort) { Klicken(ort); Klicken(ort); }
    private TextBox Inhalt(FeldEntwurf e) => Fenster.GetVisualDescendants().OfType<TextBox>().Single(t => t.DataContext == e && t.Classes.Contains("feldinhalt"));

    private void Bank()
    {
        StartenMitTresor();
        Fenster.Height = 1200;
        Warten();
        Anlegen("Konto", false, "Bankverbindung"); // steht danach im Bearbeitungsmodus
    }

    private void Eintippen(FeldEntwurf e, string text)
    {
        Inhalt(e).Focus();
        Warten();
        Tippen(text);
        Taste(Key.Tab);
    }

    [AvaloniaTest]
    public void Bic_und_Datum_werden_beim_Verlassen_formatiert_und_unklares_beanstandet()
    {
        Bank();
        Eintippen(Entwurf("BIC"), "deutdeff");
        Assert.That(Entwurf("BIC").Wert, Is.EqualTo("DEUTDEFF"));
        Klick("+ Feld hinzufügen");
        Tippen("Eröffnet");
        var datum = Entwurf("Eröffnet");
        datum.Typ = new FeldtypWahl(Feldtyp.Datum);
        Warten();
        Eintippen(datum, "11226");
        Assert.That(datum.IstDatumUnklar, Is.True);
        Bild("150-datum-unklar");
        Klick("Speichern");
        Assert.That(((FrageDialog)Haupt.Dialog!).Titel, Is.EqualTo("Datum prüfen"));
        Bild("151-datum-dialog");
        Klick("Korrigieren");
        Assert.That(Inhalt(datum).IsFocused, Is.True);
        Inhalt(datum).SelectAll();
        Tippen("110226");
        Taste(Key.S, RawInputModifiers.Control);
        if (Haupt.Dialog is FrageDialog { Titel: "Vorlage erweitern?" }) Klick("Nur in dieser Schublade");
        Assert.That(Schublade.IstBearbeitung, Is.False);
        Assert.That(Schublade.Felder.Single(f => f.Bezeichnung == "Eröffnet").Anzeige, Is.EqualTo("11.02.2026"));
    }

    [AvaloniaTest]
    public void Kartennummer_wird_ohne_Abstaende_kopiert()
    {
        StartenMitTresor();
        Fenster.Height = 1200;
        Anlegen("Karte", false, "Kreditkarte");
        Eintippen(Entwurf("Kartennummer"), "4111111111111111");
        Assert.That(Entwurf("Kartennummer").Wert, Is.EqualTo("4111 1111 1111 1111"));
        Klick("Speichern");
        Schublade.Felder.Single(f => f.Bezeichnung == "Kartennummer").KopierenCommand.Execute(null);
        Warten();
        Assert.That(Zwischenablage.Inhalt, Is.EqualTo("4111111111111111"));
    }

    [AvaloniaTest]
    public void Esc_bricht_ab_und_fragt_nur_bei_Aenderungen()
    {
        Bank();
        Taste(Key.Escape);
        Assert.That(Schublade.IstBearbeitung, Is.False);
        Klick("Bearbeiten");
        Tippen("Neue Bank");
        Taste(Key.Escape);
        Assert.That(Haupt.Dialog, Is.InstanceOf<UngespeichertDialog>());
        Taste(Key.Escape); // weiter bearbeiten
        Assert.That(Haupt.Dialog, Is.Null);
        Assert.That(Schublade.IstBearbeitung, Is.True);
        Taste(Key.Escape);
        Klick("Verwerfen");
        Assert.That(Schublade.IstBearbeitung, Is.False);

        // Eine offene Auswahlliste schließt sich zuerst
        Klick("Bearbeiten");
        var typ = Fenster.GetVisualDescendants().OfType<ComboBox>().First(c => c.IsEffectivelyVisible && c.DataContext is FeldEntwurf);
        typ.Focus();
        typ.IsDropDownOpen = true;
        Warten();
        Taste(Key.Escape);
        Assert.That(typ.IsDropDownOpen, Is.False);
        Assert.That(Schublade.IstBearbeitung, Is.True);
    }

    [AvaloniaTest]
    public void Nur_das_Inhaltsfeld_ist_blau_und_Vorlagenfelder_weisen_auf_Aenderungen_hin()
    {
        Bank();
        var bic = Entwurf("BIC");
        var blau = ((ISolidColorBrush)Fenster.FindResource(ThemeVariant.Light, "Ziellinie")!).Color;
        Color Rand(TextBox t) => ((ISolidColorBrush)t.GetVisualDescendants().OfType<Border>().Single(b => b.Name == "PART_BorderElement").BorderBrush!).Color;
        var titel = Fenster.GetVisualDescendants().OfType<TextBox>().First(t => t.DataContext == bic);
        Assert.That(Rand(Inhalt(bic)), Is.EqualTo(blau));
        Assert.That(Rand(titel), Is.Not.EqualTo(blau));

        Assert.That(bic.Vorlagenhinweis, Is.Null);
        bic.Bezeichnung = "Swift";
        Assert.That(bic.Vorlagenhinweis, Does.Contain("„Bankverbindung“").And.Contain("Anomalien"));
        Bild("152-vorlagenhinweis");
        bic.Bezeichnung = "BIC";
        Assert.That(bic.Vorlagenhinweis, Is.Null);
        bic.Typ = new FeldtypWahl(Feldtyp.Text);
        Assert.That(bic.Vorlagenhinweis, Is.Not.Null);

        // Die Angaben stehen unter dem Namen im Bearbeitungsmodus, nicht mehr in der Ansicht
        var angaben = Fenster.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Name == "Angabenzeile");
        Assert.That(angaben.IsEffectivelyVisible, Is.True);
        Klick("Abbrechen");
        Klick("Verwerfen");
        Assert.That(angaben.IsEffectivelyVisible, Is.False);
    }

    private Point Griff(VerschiebbaresFeld feld) => Mitte(Fenster.GetVisualDescendants().OfType<Border>().Single(b => b.Classes.Contains("griff") && b.DataContext == feld));

    [AvaloniaTest]
    public void Felder_einer_Schublade_mit_der_Maus_verschieben()
    {
        Bank();
        string Reihe() => string.Join(" ", Schublade.Entwuerfe.Take(4).Select(e => e.Bezeichnung));
        Assert.That(Reihe(), Is.EqualTo("Bank Kontoinhaber IBAN BIC"));
        var bank = Entwurf("Bank");
        Ziehen(Griff(bank), Griff(Entwurf("IBAN")) + new Point(0, 30));
        Assert.That(Entwurf("BIC").ZielDavor, Is.True);
        Bild("153-feld-ziehen");
        Loslassen(Griff(Entwurf("IBAN")) + new Point(0, 30));
        Assert.That(Reihe(), Is.EqualTo("Kontoinhaber IBAN Bank BIC"));
        Assert.That(bank.IstVerschoben, Is.True);
        Assert.That(Schublade.Entwuerfe.Any(e => e.IstGezogen || e.ZielDavor || e.ZielDanach), Is.False);

        // Esc beendet nur das Ziehen
        Ziehen(Griff(bank), Griff(Entwurf("Kontoinhaber")) - new Point(0, 40));
        Taste(Key.Escape);
        Loslassen(Griff(Entwurf("Kontoinhaber")));
        Assert.That(Reihe(), Is.EqualTo("Kontoinhaber IBAN Bank BIC"));
        Assert.That(Schublade.IstBearbeitung, Is.True);

        // Im Textfeld wird Text markiert, nichts gezogen
        Ziehen(Mitte(Inhalt(bank)), Griff(Entwurf("Kontoinhaber")));
        Assert.That(bank.IstGezogen, Is.False);
        Loslassen(Griff(Entwurf("Kontoinhaber")));

        // Ganz ans Ende, danach speichern
        Ziehen(Griff(bank), Griff(Schublade.Entwuerfe[^1]) + new Point(0, 40));
        Loslassen(Griff(Schublade.Entwuerfe[^1]) + new Point(0, 40));
        Klick("Speichern");
        Assert.That(Schublade.Felder[^1].Bezeichnung, Is.EqualTo("Bank"));
    }

    [AvaloniaTest]
    public void Felder_einer_Vorlage_mit_der_Maus_verschieben()
    {
        StartenMitTresor();
        _ = Tresor.VorlageBearbeitenAsync(Tresor.Vorlagen.Single(v => v.Name == "Account-Login"));
        Warten();
        var dialog = (VorlageBearbeitenDialog)Haupt.Dialog!;
        var ziel = Griff(dialog.Felder[0]) - new Point(0, 12);
        Ziehen(Griff(dialog.Felder[3]), ziel);
        Bild("154-vorlage-ziehen");
        Loslassen(ziel);
        Assert.That(string.Join(" ", dialog.Felder.Select(f => f.Bezeichnung)), Is.EqualTo("Passwort Webadresse Benutzername E-Mail"));
        Klick("Speichern");
        Assert.That(Tresor.Vorlagen.Single(v => v.Name == "Account-Login").Felder[0].Bezeichnung, Is.EqualTo("Passwort"));
    }

    [AvaloniaTest]
    public void Vergebene_Namen_werden_abgelehnt_und_die_Eingabe_bleibt()
    {
        StartenMitTresor();
        Verzeichnis("Privat"); Verzeichnis("Büro");
        Lade("Mail", "Privat"); Lade("Mail", "Büro"); Lade("Bank", "Privat");
        Waehlen("Bank");
        Tresor.UmbenennenCommand.Execute(null);
        Warten();
        ((NameDialog)Haupt.Dialog!).Name = "mail";
        Taste(Key.Enter);
        Assert.That(((NameDialog)Haupt.Dialog!).Fehler, Does.Contain("In „Privat“"));
        Bild("155-name-vergeben");
        Klick("Abbrechen");

        // Im Bearbeitungsmodus geht dabei nichts verloren
        Klick("Bearbeiten");
        Schublade.NameEntwurf = "Mail";
        Schublade.NotizenEntwurf = "wichtig";
        Klick("Speichern");
        Assert.That(Schublade.Fehler, Does.Contain("gibt es bereits"));
        Assert.That(Schublade.NotizenEntwurf, Is.EqualTo("wichtig"));
        Schublade.NameEntwurf = "Sparkasse";
        Klick("Speichern");
        Assert.That(Schublade.IstBearbeitung, Is.False);

        var mail = Knoten("Büro").Kinder.Single();
        _ = Tresor.AblegenAsync([mail], Knoten("Privat"), Ylkm.UI.ViewModels.Ablage.Hinein);
        Warten();
        Assert.That(((dynamic)Haupt.Dialog!).Titel, Is.EqualTo("Das geht nicht"));
        Assert.That(BaumAlsText(), Is.EqualTo("Privat[Mail Sparkasse] Büro[Mail]"));
    }

    [AvaloniaTest]
    public void Verzeichnisinhalt_steht_rechts_und_laesst_sich_dort_oeffnen()
    {
        StartenMitTresor();
        Verzeichnis("Finanzen"); Verzeichnis("Banken", "Finanzen"); Verzeichnis("Leer", "Finanzen"); Lade("Schufa", "Finanzen");
        Verzeichnis("Inland", "Banken"); Lade("Giro", "Inland");
        Knoten("Finanzen").IstAufgeklappt = false;
        Waehlen(null);
        Warten();
        Klicken(Zeile("Finanzen"));

        var liste = Fenster.GetVisualDescendants().OfType<ListBox>().Single(l => l.Name == "Inhaltsliste");
        string Rechts() => string.Join(" ", liste.GetVisualDescendants().OfType<ListBoxItem>().Select(i => ((KnotenViewModel)i.DataContext!).Name));
        string Pfad() => string.Join(" › ", Tresor.Verzeichnispfad.Select(p => p.Knoten.Name));
        void Oeffnen(string name) => Doppelt(Mitte(liste.GetVisualDescendants().OfType<ListBoxItem>().Single(i => ((KnotenViewModel)i.DataContext!).Name == name)));

        Assert.That(Rechts(), Is.EqualTo("Banken Leer Schufa"));
        Bild("156-inhalt-rechts");
        Oeffnen("Banken");
        Oeffnen("Inland");
        Assert.That(Pfad(), Is.EqualTo("Finanzen › Banken › Inland"));
        Assert.That(Rechts(), Is.EqualTo("Giro"));
        Assert.That(Tresor.AuswahlAngaben, Does.Contain("1 Tresorschublade"));
        Application.Current!.RequestedThemeVariant = ThemeVariant.Dark;
        Bild("157-pfad-dunkel");
        Oeffnen("Giro");
        Assert.That(Schublade.Name, Is.EqualTo("Giro"));

        Waehlen("Inland");
        var zurueck = Fenster.GetVisualDescendants().OfType<Button>().First(b => b.Classes.Contains("pfad") && b.IsEffectivelyVisible);
        Klicken(Mitte(zurueck));
        Assert.That(Pfad(), Is.EqualTo("Finanzen"));
        Waehlen("Leer");
        Assert.That(Tresor.IstVerzeichnisLeer, Is.True);
        Bild("158-leer");
    }

    [AvaloniaTest]
    public void Hilfe_mit_blauen_Ueberschriften_und_Abstand()
    {
        StartenMitTresor();
        Taste(Key.F1);
        Assert.That(Fenster.GetVisualDescendants().OfType<TextBlock>().Any(t => t.Classes.Contains("blau") && t.IsEffectivelyVisible), Is.True);
        Bild("159-hilfe");
        ((HilfeDialog)Haupt.Dialog!).Reiter = 1;
        Bild("160-tasten");
        Klick("Schließen");
        _ = Haupt.ZeigenAsync(new InfoDialog(Haupt) { Reiter = 1 });
        Warten();
        Bild("161-lizenz");
        ((InfoDialog)Haupt.Dialog!).Reiter = 2;
        Warten();
        Bild("162-fremd");
        var liste = Fenster.GetVisualDescendants().OfType<ListBox>().Single(l => l.Name == "Lizenztext");
        liste.FindDescendantOfType<ScrollViewer>()!.Offset = new Vector(0, 1500);
        Bild("163-fremd-unten");
    }

    [AvaloniaTest]
    public void Lizenztexte_behalten_ihren_Wortlaut()
    {
        foreach (string name in new[] { "LICENSE", "THIRD-PARTY-NOTICES.txt" })
        {
            using var quelle = new StreamReader(typeof(HauptView).Assembly.GetManifestResourceStream(name)!);
            string text = quelle.ReadToEnd();
            var absaetze = Lizenztext.Aufbereiten(text);
            Assert.That(Woerter(string.Join(' ', absaetze.Select(a => a.Text))), Is.EqualTo(Woerter(text)), name);
            if (Environment.GetEnvironmentVariable("TRESOR_BILDER") is { } ordner)
                File.WriteAllLines(Path.Combine(ordner, name + ".absaetze.txt"), absaetze.Select(a => $"{(a.IstTitellinie ? "T" : a.IstLinie ? "L" : a.Ausrichtung.ToString()[..1])}{a.Rand.Left:00}{(a.Rand.Top > 0 ? "+" : " ")}| {a.Text}"));
        }
        Assert.That(Lizenztext.Aufbereiten(new StreamReader(typeof(HauptView).Assembly.GetManifestResourceStream("THIRD-PARTY-NOTICES.txt")!).ReadToEnd()).Count(a => a.IstTitellinie), Is.EqualTo(26));

        // Nur Buchstaben und Ziffern, denn Linien, Umbrüche und Kommentarzeichen dürfen sich ändern
        static string Woerter(string text) => string.Concat(text.Where(char.IsLetterOrDigit));
    }

    [AvaloniaTest]
    public void Mac_und_Ip_Adresse_als_Feldtyp()
    {
        StartenMitTresor();
        Anlegen("Drucker", false);
        Klick("+ Feld hinzufügen");
        Tippen("MAC");
        Entwurf("MAC").Typ = new FeldtypWahl(Feldtyp.MacAdresse);
        Warten();
        Eintippen(Entwurf("MAC"), "fe12z8f9ab86");
        Assert.That(Entwurf("MAC").Wert, Is.EqualTo("FE:12:Z8:F9:AB:86"));
        Klick("+ Feld hinzufügen");
        Tippen("IP");
        Entwurf("IP").Typ = new FeldtypWahl(Feldtyp.IpAdresse);
        Warten();
        Eintippen(Entwurf("IP"), "192.168.1.10/24");
        Bild("164-mac-ip");
        Klick("Speichern");
        Assert.That(Schublade.Felder.Select(f => f.Anzeige), Is.EqualTo(new[] { "FE:12:Z8:F9:AB:86", "192.168.1.10/24" }));
        _ = Tresor.VorlageSpeichernAsync(Schublade.Id);
        Warten();
        Tippen("Netzgerät");
        Taste(Key.Enter);
        _ = Tresor.VorlageBearbeitenAsync(Tresor.Vorlagen.Single(v => v.Name == "Netzgerät"));
        Warten();
        Bild("165-vorlage-ip");
    }
}
