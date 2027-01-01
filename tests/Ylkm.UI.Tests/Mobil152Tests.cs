using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Input;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Ylkm.Core;
using Ylkm.Core.Speicherung;
using Ylkm.UI.Mobil;
using Ylkm.UI.ViewModels;

namespace Ylkm.UI.Tests;

/// <summary>Android 1.5.2: Fingerabdruck und Verschieben mit dem Finger.</summary>
public class Mobil152Tests : OberflaechenTest
{
    [TearDown]
    public void Hell()
    {
        if (Application.Current is not null) Application.Current.RequestedThemeVariant = ThemeVariant.Light;
    }

    private void Geraet(double breite = 360, double hoehe = 760)
    {
        TresorSitzung.Erstellen(new DateiSpeicher(Pfad), Passwort).Dispose();
        MobilStarten(breite, hoehe, Pfad);
        Oeffnen();
    }

    private void Oeffnen()
    {
        Tippen(Passwort);
        Taste(Key.Enter);
        WartenBis(() => Haupt.Inhalt is TresorViewModel);
    }

    private void Tipp(Point ort)
    {
        var finger = Fenster.TouchBegin(ort);
        Fenster.TouchEnd(finger, ort);
        Warten();
    }

    private Point Mitte(Control c, double hoehe = 0.5) => c.TranslatePoint(new Point(c.Bounds.Width / 2, c.Bounds.Height * hoehe), Fenster)!.Value;

    private Button? Suche(string text) => Fenster.GetVisualDescendants().OfType<Button>().LastOrDefault(b => b.IsEffectivelyVisible && b.IsEffectivelyEnabled
        && (b.Content as string == text || AutomationProperties.GetName(b) == text || b.GetVisualDescendants().OfType<TextBlock>().Any(t => t.Text == text && t.IsEffectivelyVisible)));

    private void Tipp(string text)
    {
        var knopf = Suche(text) ?? throw new AssertionException($"„{text}“ fehlt");
        knopf.BringIntoView();
        Warten();
        Tipp(Mitte(knopf));
    }

    private Listenknopf Zeilenknopf(string name) => Fenster.GetVisualDescendants().OfType<Listenknopf>().Single(b => b.IsEffectivelyVisible && ((KnotenViewModel)b.DataContext!).Name == name);
    private string Zeilen() => string.Join(" ", Fenster.GetVisualDescendants().OfType<Listenknopf>().Where(b => b.IsEffectivelyVisible).Select(b => ((KnotenViewModel)b.DataContext!).Name));

    private void Beispiel()
    {
        foreach (var (ort, name, verzeichnis) in new[] { ("", "Bank", true), ("", "Shop", true), ("", "Vereine", true), ("Bank", "Depots", true), ("Bank", "Giro", false), ("", "Mail", false), ("", "WLAN", false), ("", "Zeitung", false) })
        {
            Tresor.Auswahl = ort == "" ? null : Knoten(ort);
            _ = verzeichnis ? Tresor.NeuesVerzeichnisCommand.ExecuteAsync(null) : Tresor.NeueSchubladeCommand.ExecuteAsync(null);
            Warten();
            Tippen(name);
            Taste(Key.Enter);
            Warten();
            if (Mobil.Offen is { IstBearbeitung: true } offen) offen.AbbrechenCommand.Execute(null);
            Warten();
        }
        Mobil.BereichWaehlenCommand.Execute(Bereich.Favoriten);
        Mobil.BereichWaehlenCommand.Execute(Bereich.Tresor);
        while (Mobil.Ort is not null) Mobil.Zurueck();
        Warten();
        Assert.That(BaumAlsText(), Is.EqualTo("Bank[Depots Giro] Shop Vereine Mail WLAN Zeitung"));
    }

    private IHeadlessTouchPointer _finger = null!;

    /// <summary>Lange halten, bis der Eintrag am Finger hängt.</summary>
    private void Greifen(string name)
    {
        var ort = Mitte(Zeilenknopf(name));
        _finger = Fenster.TouchBegin(ort);
        Verstreichen(800);
        Assert.That(Mobil.HatBlatt, Is.True, "zuerst kommen die Funktionen");
        Verstreichen(700);
        Assert.That(Mobil.HatBlatt, Is.False);
        Assert.That(Knoten(name).IstGezogen, Is.True);
    }

    private void Ziehen(Point ort) { Fenster.TouchMove(_finger, ort); Warten(); }
    private void Los(Point ort) { Fenster.TouchEnd(_finger, ort); Warten(); WartenBis(() => !Tresor.Baum.Any(k => k.IstGezogen)); }

    [AvaloniaTest]
    public void Verschieben_wie_ein_App_Symbol()
    {
        Geraet();
        Beispiel();
        // zwischen zwei Schubladen: die Nachbarn weichen aus
        Greifen("Zeitung");
        var ort = Mitte(Zeilenknopf("WLAN"), 0.1);
        Ziehen(ort);
        Assert.That((Knoten("Mail").WeichtHoch, Knoten("WLAN").WeichtRunter), Is.EqualTo((true, true)));
        Verstreichen(250);
        Bild("m60-zwischenraum");
        Los(ort);
        Assert.That(BaumAlsText(), Is.EqualTo("Bank[Depots Giro] Shop Vereine Mail Zeitung WLAN"));
        Assert.That(Knoten("Mail").WeichtHoch, Is.False);
        Assert.That(Mobil.Offen, Is.Null, "Loslassen ist kein Antippen");

        // Verzeichnisse untereinander
        Greifen("Vereine");
        ort = Mitte(Zeilenknopf("Bank"), 0.1);
        Ziehen(ort);
        Los(ort);
        Assert.That(BaumAlsText(), Does.StartWith("Vereine Bank["));

        // kurz über einem Verzeichnis loslassen legt darin ab
        Greifen("Mail");
        ort = Mitte(Zeilenknopf("Shop"));
        Ziehen(ort);
        Bild("m61-hinein");
        Los(ort);
        Assert.That(BaumAlsText(), Is.EqualTo("Vereine Bank[Depots Giro] Shop[Mail] Zeitung WLAN"));
        Assert.That(Mobil.Ort, Is.Null, "die Seite bleibt stehen");
    }

    [AvaloniaTest]
    public void Verweilen_oeffnet_Verzeichnisse_und_fuehrt_wieder_heraus()
    {
        Geraet();
        Beispiel();
        Greifen("Mail");
        var ort = Mitte(Zeilenknopf("Bank"));
        Ziehen(ort);
        Verstreichen(1100);
        Assert.That(Mobil.Ort?.Name, Is.EqualTo("Bank"));
        Assert.That(Zeilen(), Is.EqualTo("Depots Giro"));
        // darunter liegt jetzt „Depots“, es öffnet sich erst nach einer Bewegung
        Verstreichen(1000);
        Assert.That(Mobil.Ort?.Name, Is.EqualTo("Bank"));
        ort = Mitte(Zeilenknopf("Giro"), 0.9);
        Ziehen(ort);
        Verstreichen(250);
        Bild("m62-naechste-ebene");
        ort = Mitte(Zeilenknopf("Depots"));
        Ziehen(ort);
        Verstreichen(1100);
        Assert.That(Mobil.Ort?.Name, Is.EqualTo("Depots"));
        // oben verweilen: zurück
        ort = new Point(100, 30);
        Ziehen(ort);
        Verstreichen(1100);
        Assert.That(Mobil.Ort?.Name, Is.EqualTo("Bank"));
        ort = Mitte(Zeilenknopf("Giro"), 0.9);
        Ziehen(ort);
        Los(ort);
        Assert.That(BaumAlsText(), Is.EqualTo("Bank[Depots Giro Mail] Shop Vereine WLAN Zeitung"));

        // auf die freie Fläche: ans Ende der Seite. Ins eigene Verzeichnis geht es nicht.
        Greifen("Depots");
        ort = new Point(180, 560);
        Ziehen(ort);
        Los(ort);
        Assert.That(BaumAlsText(), Does.StartWith("Bank[Depots Giro Mail]"));
    }

    [AvaloniaTest]
    public void Verzeichnis_ueber_einer_Schublade_ablegen()
    {
        Geraet();
        Beispiel();
        Greifen("Shop");
        Ziehen(Mitte(Zeilenknopf("Bank")));
        Verstreichen(1100);
        Assert.That(Mobil.Ort?.Name, Is.EqualTo("Bank"));
        var ort = Mitte(Zeilenknopf("Giro"));
        Ziehen(ort);
        Los(ort);
        Assert.That(BaumAlsText(), Does.StartWith("Bank[Depots Shop Giro]"));
    }

    [AvaloniaTest]
    public void Verschieben_nach_hebt_den_Eintrag_hervor()
    {
        Geraet();
        Beispiel();
        var finger = Fenster.TouchBegin(Mitte(Zeilenknopf("Mail")));
        Verstreichen(800);
        Fenster.TouchEnd(finger, Mitte(Zeilenknopf("Mail")));
        Warten();
        Assert.That(Mobil.HatBlatt, Is.True);
        Tipp("Verschieben nach …");
        WartenBis(() => Mobil.HatVerschiebung);
        Assert.That(Knoten("Mail").IstGezogen, Is.True);
        Bild("m63-verschieben-nach");
        // sofort ziehbar, ohne langes Halten
        var ort = Mitte(Zeilenknopf("Zeitung"), 0.9);
        _finger = Fenster.TouchBegin(Mitte(Zeilenknopf("Mail")));
        Ziehen(ort);
        Los(ort);
        Assert.That(BaumAlsText(), Is.EqualTo("Bank[Depots Giro] Shop Vereine WLAN Zeitung Mail"));
        Assert.That(Mobil.HatVerschiebung, Is.False);

        // oder hingehen und „Hierher“
        finger = Fenster.TouchBegin(Mitte(Zeilenknopf("Shop")));
        Verstreichen(800);
        Fenster.TouchEnd(finger, Mitte(Zeilenknopf("Shop")));
        Warten();
        Tipp("Verschieben nach …");
        Tipp(Mitte(Zeilenknopf("Bank")));
        Assert.That(Mobil.Ort?.Name, Is.EqualTo("Bank"));
        Bild("m64-hierher");
        Tipp("Hierher");
        WartenBis(() => !Mobil.HatVerschiebung);
        Assert.That(BaumAlsText(), Is.EqualTo("Bank[Depots Shop Giro] Vereine WLAN Zeitung Mail"));
    }

    [AvaloniaTest]
    public void Blaettern_verschiebt_nichts()
    {
        Geraet(640, 330);
        Beispiel();
        var ort = Mitte(Zeilenknopf("Bank"));
        _finger = Fenster.TouchBegin(ort);
        Verstreichen(100);
        for (int i = 1; i <= 6; i++) Ziehen(ort + new Point(0, i * 8));
        Verstreichen(1500);
        Assert.That((Mobil.HatBlatt, Knoten("Bank").IstGezogen), Is.EqualTo((false, false)));
        Fenster.TouchEnd(_finger, ort + new Point(0, 48));
        Warten();
        Zeilenknopf("Vereine").BringIntoView();
        Warten();
        Greifen("Vereine");
        ort = Mitte(Zeilenknopf("Shop"), 0.1);
        Ziehen(ort);
        Verstreichen(250);
        Bild("m65-quer");
        Los(ort);
        Assert.That(BaumAlsText(), Does.StartWith("Bank[Depots Giro] Vereine Shop"));
    }

    [AvaloniaTest]
    public void Favoriten_nur_untereinander()
    {
        Geraet();
        Beispiel();
        foreach (string name in new[] { "Giro", "Mail", "WLAN" })
        {
            Tresor.Auswahl = Knoten(name);
            Tresor.FavoritUmschaltenCommand.Execute(null);
            Warten();
        }
        Tipp("Favoriten");
        string vorher = Zeilen();
        Assert.That(vorher, Is.EqualTo("Giro Mail WLAN"));
        Greifen2("WLAN");
        var ort = Mitte(Zeilenknopf("Mail"), 0.1);
        Ziehen(ort);
        Fenster.TouchEnd(_finger, ort);
        Warten();
        WartenBis(() => Zeilen() == "Giro WLAN Mail");
        Assert.That(BaumAlsText(), Does.EndWith("Bank[Depots Giro] Shop Vereine Mail WLAN Zeitung"), "im Tresor bleibt alles an seinem Platz");
        // nicht nach außerhalb
        Greifen2("WLAN");
        ort = Mitte(Zeilenknopf("Giro"));
        Ziehen(ort);
        Verstreichen(1100);
        Assert.That(Mobil.Bereich, Is.EqualTo(Bereich.Favoriten));
        Assert.That(Mobil.Ort, Is.Null);
        Fenster.TouchEnd(_finger, new Point(180, 20));
        Warten();
        Assert.That(Zeilen(), Is.EqualTo("Giro WLAN Mail"));

        void Greifen2(string name)
        {
            _finger = Fenster.TouchBegin(Mitte(Zeilenknopf(name)));
            Verstreichen(1500);
        }
    }

    [AvaloniaTest]
    public void Fingerabdruck()
    {
        Finger = new Fingerattrappe();
        Geraet();
        WartenBis(() => Haupt.Dialog is FrageDialog);
        Assert.That(((FrageDialog)Haupt.Dialog!).Text, Does.StartWith("Möchten Sie sich zukünftig schneller per Fingerabdruck anmelden?"));
        Bild("m66-finger-frage");
        Tipp("Ja");
        WartenBis(() => Finger.Bestaetigt == 1);
        Assert.That(Tresor.HatFingerabdruck, Is.True);

        Haupt.SperrenCommand.Execute(null);
        WartenBis(() => Haupt.Inhalt is StartViewModel);
        Bild("m67-finger-start");
        Tipp("Mit Fingerabdruck öffnen");
        WartenBis(() => Haupt.Inhalt is TresorViewModel);
        Verstreichen(100);
        Assert.That(Haupt.Dialog, Is.Null, "gefragt wird nur einmal");

        Tipp("Mehr");
        Bild("m68-mehr-finger");
        Tipp("Mit Fingerabdruck anmelden");
        WartenBis(() => !Finger.Eingerichtet(Pfad));
        Tipp("Mit Fingerabdruck anmelden");
        WartenBis(() => Finger.Bestaetigt == 2);

        // Neues Master-Passwort: Der alte Schlüssel gilt nicht mehr, der Finger wird neu bestätigt
        _ = Tresor.MasterpasswortAendernAsync();
        Warten();
        var dialog = (PasswortDialog)Haupt.Dialog!;
        (dialog.Bisher, dialog.Neu, dialog.Wiederholung) = (Passwort, "ein ganz anderes Passwort 9", "ein ganz anderes Passwort 9");
        dialog.AendernCommand.Execute(null);
        WartenBis(() => Haupt.Dialog is FrageDialog);
        Tipp("OK");
        WartenBis(() => Finger.Bestaetigt == 3);
        Haupt.SperrenCommand.Execute(null);
        WartenBis(() => Haupt.Inhalt is StartViewModel);
        Tipp("Mit Fingerabdruck öffnen");
        WartenBis(() => Haupt.Inhalt is TresorViewModel);

        // Veralteter Schlüssel, zum Beispiel weil ein Backup zurückgeholt wurde: verständliche Meldung, danach nur noch das Passwort
        Finger.Abgelegt[Pfad][0] ^= 1;
        Haupt.SperrenCommand.Execute(null);
        WartenBis(() => Haupt.Inhalt is StartViewModel);
        Tipp("Mit Fingerabdruck öffnen");
        WartenBis(() => ((StartViewModel)Haupt.Inhalt).Fehler is not null);
        Assert.That(Finger.Eingerichtet(Pfad), Is.False);
        Assert.That(Suche("Mit Fingerabdruck öffnen"), Is.Null);
        Bild("m69-finger-veraltet");
    }

    [AvaloniaTest]
    public void Ohne_Zustimmung_kein_Symbol()
    {
        Finger = new Fingerattrappe();
        Geraet();
        WartenBis(() => Haupt.Dialog is FrageDialog);
        Tipp("Nein danke");
        Haupt.SperrenCommand.Execute(null);
        WartenBis(() => Haupt.Inhalt is StartViewModel);
        Assert.That(Suche("Mit Fingerabdruck öffnen"), Is.Null);
        Oeffnen();
        Verstreichen(100);
        Assert.That(Haupt.Dialog, Is.Null, "nicht noch einmal fragen");
        Tipp("Mehr");
        Finger.Verfuegbar = false;
        Mobil.BereichWaehlenCommand.Execute(Bereich.Tresor);
        Mobil.BereichWaehlenCommand.Execute(Bereich.Mehr);
        Warten();
        Assert.That(Suche("Mit Fingerabdruck anmelden"), Is.Null, "ausgegraut, wenn kein Finger hinterlegt ist");
    }

    [AvaloniaTest]
    public void Schublade_Schloss_Speichern_und_Felder_ziehen()
    {
        Geraet();
        Beispiel();
        Tipp(Mitte(Zeilenknopf("Mail")));
        Assert.That(Mobil.Offen, Is.Not.Null);
        var (schloss, stern) = (Suche("Tresor sperren")!, Suche("Favorit")!);
        Assert.That(Mitte(schloss).X, Is.LessThan(Mitte(stern).X));
        Tipp("Bearbeiten");
        foreach (string titel in new[] { "Eins", "Zwei", "Drei" })
        {
            Mobil.Offen!.FeldHinzufuegenCommand.Execute(null);
            Mobil.Offen.Entwuerfe[^1].Bezeichnung = titel;
            Mobil.Offen.Entwuerfe[^1].Wert = titel;
            Warten();
            Mobil.BlattSchliessen();
        }
        Warten();
        var griffe = Fenster.GetVisualDescendants().OfType<Button>().Where(b => b.Classes.Contains("griff") && b.IsEffectivelyVisible).ToList();
        var letzter = griffe.Single(g => ((FeldEntwurf)g.DataContext!).Bezeichnung == "Drei");
        var erster = griffe.Single(g => ((FeldEntwurf)g.DataContext!).Bezeichnung == "Eins");
        letzter.BringIntoView();
        Warten();
        _finger = Fenster.TouchBegin(Mitte(letzter));
        Verstreichen(600);
        var ort = Mitte(erster, 0.05);
        Ziehen(ort);
        Verstreichen(250);
        Bild("m70-felder");
        Fenster.TouchEnd(_finger, ort);
        Warten();
        Assert.That(string.Join(" ", Mobil.Offen!.Entwuerfe.Select(f => f.Bezeichnung)), Does.EndWith("Drei Eins Zwei"));
        Assert.That(Mobil.HatBlatt, Is.False);

        // Zurück: Weiter bearbeiten, Verwerfen, Speichern
        Mobil.Zurueck();
        Warten();
        Bild("m71-ungespeichert");
        Tipp(Mitte(Fenster.GetVisualDescendants().OfType<Button>().Last(b => b.IsEffectivelyVisible && b.Content as string == "Speichern" && b.FindAncestorOfType<DialogView>() is not null)));
        WartenBis(() => Mobil.Offen is { IstBearbeitung: false });
        Bild("m72-ansicht");
        Tipp("Tresor sperren");
        WartenBis(() => Haupt.Inhalt is StartViewModel);
    }

    [AvaloniaTest]
    public void Vorlagen_ziehen_und_noch_einmal_Tresor_antippen()
    {
        Geraet();
        Beispiel();
        Tipp(Mitte(Zeilenknopf("Bank")));
        Tipp(Mitte(Zeilenknopf("Depots")));
        Tipp("Tresor");
        Assert.That(Mobil.Ort?.Name, Is.EqualTo("Bank"));
        Tipp("Tresor");
        Assert.That(Mobil.Ort, Is.Null);
        Tipp("Mehr");
        Application.Current!.RequestedThemeVariant = ThemeVariant.Dark;
        Bild("m73-mehr-dunkel");
        foreach (var s in Fenster.GetVisualDescendants().OfType<ScrollViewer>().Where(s => s.IsEffectivelyVisible)) s.ScrollToEnd();
        Bild("m74-mehr-ende");
        Tipp("Vorlagen");
        var dialog = (VorlagenDialog)Haupt.Dialog!;
        string dritte = dialog.Eintraege[2].Name, erste = dialog.Eintraege[0].Name;
        Point Ort(string name, double h) => Mitte(Fenster.GetVisualDescendants().OfType<Button>().Single(b => b.IsEffectivelyVisible && b.DataContext is VorlagenZeile z && z.Name == name), h);
        _finger = Fenster.TouchBegin(Ort(dritte, 0.5));
        Verstreichen(600);
        var ort = Ort(erste, 0.1);
        Ziehen(ort);
        Verstreichen(250);
        Bild("m75-vorlagen");
        Fenster.TouchEnd(_finger, ort);
        Warten();
        WartenBis(() => dialog.Eintraege[0].Name == dritte);
        Assert.That(Mobil.HatBlatt, Is.False);
    }
}
