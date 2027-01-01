using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Input;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Ylkm.Core;
using Ylkm.Core.Modell;
using Ylkm.Core.Speicherung;
using Ylkm.UI.Mobil;
using Ylkm.UI.ViewModels;

namespace Ylkm.UI.Tests;

/// <summary>Android-Oberfläche: Finger statt Maus, Seiten statt Baum, hoch und quer.</summary>
public class MobilTests : OberflaechenTest
{
    [TearDown]
    public void Hell()
    {
        if (Application.Current is not null) Application.Current.RequestedThemeVariant = ThemeVariant.Light;
    }

    private MobilView Ansicht => Fenster.GetVisualDescendants().OfType<MobilView>().Single();

    private void Geraet(double breite, double hoehe, bool mitTresor = true)
    {
        if (mitTresor) TresorSitzung.Erstellen(new DateiSpeicher(Pfad), Passwort).Dispose();
        MobilStarten(breite, hoehe, mitTresor ? Pfad : null);
        if (!mitTresor) return;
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

    private void Halten(Point ort)
    {
        var finger = Fenster.TouchBegin(ort);
        Verstreichen(900);
        Fenster.TouchEnd(finger, ort);
        Warten();
    }

    private Point Mitte(Control c)
    {
        c.BringIntoView();
        Warten();
        return c.TranslatePoint(new Point(c.Bounds.Width / 2, c.Bounds.Height / 2), Fenster)!.Value;
    }

    /// <summary>Sichtbarer, bedienbarer Knopf mit diesem Text oder dieser Bezeichnung für Vorleseprogramme.</summary>
    private Button Suchknopf(string text) => Fenster.GetVisualDescendants().OfType<Button>().Last(b => b.IsEffectivelyVisible && b.IsEffectivelyEnabled
        && (b.Content as string == text || AutomationProperties.GetName(b) == text || b.GetVisualDescendants().OfType<TextBlock>().Any(t => t.Text == text && t.IsEffectivelyVisible)));

    private bool Gibt(string text) => Fenster.GetVisualDescendants().OfType<Button>().Any(b => b.IsEffectivelyVisible && b.IsEffectivelyEnabled
        && (b.Content as string == text || AutomationProperties.GetName(b) == text));

    private void Tipp(string text) => Tipp(Mitte(Suchknopf(text)));

    private Listenknopf Zeilenknopf(string name) => Fenster.GetVisualDescendants().OfType<Listenknopf>().Single(b => b.IsEffectivelyVisible && ((KnotenViewModel)b.DataContext!).Name == name);
    private void TippZeile(string name) => Tipp(Mitte(Zeilenknopf(name)));
    private void HaltenZeile(string name) => Halten(Mitte(Zeilenknopf(name)));
    private string Zeilen() => string.Join(" ", Fenster.GetVisualDescendants().OfType<Listenknopf>().Where(b => b.IsEffectivelyVisible).Select(b => ((KnotenViewModel)b.DataContext!).Name));
    private void Zurueck() { Assert.That(Ansicht.Zurueck(), Is.True); Warten(); }

    private void Neu(string art, string name, string? vorlage = null)
    {
        Tipp("Neu anlegen");
        Tipp(art);
        if (vorlage is not null) ((NameDialog)Haupt.Dialog!).Vorlage = ((NameDialog)Haupt.Dialog!).Vorlagen!.Single(v => v.Name == vorlage);
        Tippen(name);
        Tipp("Anlegen");
        if (art != "Tresorschublade") return;
        Assert.That(Mobil.Offen!.IstBearbeitung, Is.True);
        Tipp("Abbrechen");
        if (!Mobil.IstZweispaltig) Zurueck();
    }

    private void Beispiel()
    {
        Neu("Verzeichnis", "Finanzen"); Neu("Verzeichnis", "Shopping"); Neu("Tresorschublade", "WLAN");
        TippZeile("Finanzen");
        Neu("Verzeichnis", "Bank A"); Neu("Verzeichnis", "Bank B"); Neu("Tresorschublade", "Giro", "Bankverbindung"); Neu("Tresorschublade", "Schufa");
        Zurueck();
    }

    /// <summary>Kein sichtbares Bedienelement darf über den Rand ragen.</summary>
    private void NichtsRagtHinaus(string wo)
    {
        Warten();
        foreach (var c in Fenster.GetVisualDescendants().OfType<Control>().Where(c => c is Button or TextBox or ComboBox or CheckBox or TextBlock or ToggleSwitch
            && c.IsEffectivelyVisible && c.Bounds.Width > 0 && c.FindAncestorOfType<TextBox>() is null && c is not TextBlock { TextWrapping: Avalonia.Media.TextWrapping.NoWrap, Text: ['=', ..] }))
        {
            double links = c.TranslatePoint(default, Fenster)!.Value.X, rechts = links + c.Bounds.Width;
            string was = (c as TextBlock)?.Text ?? (c as ContentControl)?.Content as string ?? c.GetType().Name;
            Assert.That(rechts, Is.LessThanOrEqualTo(Fenster.Bounds.Width + 0.6), $"{wo}: „{was}“");
            Assert.That(links, Is.GreaterThanOrEqualTo(-0.6), $"{wo}: „{was}“");
        }
        // Beschriftungen von Knöpfen und Hinweistexte in Eingabefeldern müssen ganz lesbar sein
        foreach (var t in Fenster.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible && t.Bounds.Width > 0 && t.TextTrimming == Avalonia.Media.TextTrimming.None && !string.IsNullOrEmpty(t.Text)
            && (t.FindAncestorOfType<Button>() is not null || t.FindAncestorOfType<TextBox>() is not null)))
            Assert.That(t.TextLayout.Width, Is.LessThanOrEqualTo((t.GetVisualParent() as Control)!.Bounds.Width + 1), $"{wo}: „{t.Text}“ ist abgeschnitten");
        foreach (var t in Fenster.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible && t.FindAncestorOfType<Umrandung>() is not null))
            Assert.That(t.TextLayout.TextLines.Any(z => z.HasCollapsed), Is.False, $"{wo}: „{t.Text}“ ist gekürzt");
    }

    [AvaloniaTest]
    public void Verzeichnisse_oeffnen_sich_als_Seiten()
    {
        Geraet(360, 760);
        Beispiel();
        Assert.That(Zeilen(), Is.EqualTo("Finanzen Shopping WLAN"));
        Assert.That(Knoten("Finanzen").Inhaltsangabe, Is.EqualTo("2 Verzeichnisse, 2 Schubladen"));
        Bild("m01-tresor");
        NichtsRagtHinaus("Tresor");
        TippZeile("Finanzen");
        Assert.That(Zeilen(), Is.EqualTo("Bank A Bank B Giro Schufa"));
        Assert.That((Mobil.Listentitel, Mobil.Pfad), Is.EqualTo(("Finanzen", "Test ›")));
        Bild("m02-verzeichnis");
        TippZeile("Bank A");
        Assert.That(Mobil.Pfad, Is.EqualTo("Test › Finanzen ›"));
        Assert.That(Mobil.IstLeer, Is.True);
        Neu("Tresorschublade", "Depot");
        Assert.That(BaumAlsText(), Does.StartWith("Finanzen[Bank A[Depot]"));
        Zurueck();
        TippZeile("Giro");
        Assert.That(Mobil.Schubladenpfad, Is.EqualTo("Test › Finanzen ›"));
        Bild("m03-schublade");
        NichtsRagtHinaus("Schublade");
        Zurueck();
        Assert.That(Mobil.Ort!.Name, Is.EqualTo("Finanzen"));
        Zurueck();
        Assert.That(Ansicht.Zurueck(), Is.False, "ganz oben übernimmt Android");
    }

    [AvaloniaTest]
    public void Langes_Tippen_oeffnet_die_Funktionen_und_bleibt_auf_der_Seite()
    {
        Geraet(360, 760);
        Beispiel();
        TippZeile("Finanzen");
        HaltenZeile("Giro");
        Assert.That(((Funktionsblatt)Mobil.Blatt!).Titel, Is.EqualTo("Giro"));
        Assert.That(Mobil.Offen, Is.Null, "die Schublade öffnet sich dabei nicht");
        Bild("m04-funktionen");
        NichtsRagtHinaus("Funktionen");
        Tipp("Umbenennen");
        ((NameDialog)Haupt.Dialog!).Name = "Schufa";
        Tipp("Umbenennen");
        Assert.That(((NameDialog)Haupt.Dialog!).Fehler, Does.Contain("gibt es bereits"));
        Bild("m05-name-vergeben");
        ((NameDialog)Haupt.Dialog!).Name = "Girokonto";
        Tipp("Umbenennen");
        Assert.That(Zeilen(), Is.EqualTo("Bank A Bank B Girokonto Schufa"));
        Assert.That(Mobil.Ort!.Name, Is.EqualTo("Finanzen"));

        HaltenZeile("Schufa");
        Tipp("Verschieben nach …");
        NichtsRagtHinaus("Verschieben");
        Tipp("Zielverzeichnis aus einer Liste wählen");
        Bild("m06-ziel");
        NichtsRagtHinaus("Ziel");
        ((ZielDialog)Haupt.Dialog!).Auswahl = ((ZielDialog)Haupt.Dialog!).Ziele.Single(z => z.Name == "Bank B");
        Tipp("Verschieben");
        Assert.That(Zeilen(), Is.EqualTo("Bank A Bank B Girokonto"), "die Seite bleibt");
        HaltenZeile("Bank A");
        Tipp("In den Papierkorb");
        Tipp("In den Papierkorb");
        Assert.That(Zeilen(), Is.EqualTo("Bank B Girokonto"));

        // Funktionen für das Verzeichnis selbst
        Tipp("Funktionen für dieses Verzeichnis");
        Assert.That(((Funktionsblatt)Mobil.Blatt!).Titel, Is.EqualTo("Finanzen"));
        Zurueck();
        Assert.That(Mobil.HatBlatt, Is.False);
        Tipp("Funktionen für dieses Verzeichnis");
        Tipp("In den Papierkorb");
        Tipp("In den Papierkorb");
        Assert.That((Mobil.Ort, Zeilen()), Is.EqualTo(((KnotenViewModel?)null, "Shopping WLAN")));
    }

    [AvaloniaTest]
    public void Mehrere_auswaehlen_und_gemeinsam_verschieben()
    {
        Geraet(360, 760);
        Beispiel();
        TippZeile("Finanzen");
        HaltenZeile("Giro");
        Tipp("Mehrere auswählen");
        TippZeile("Schufa");
        TippZeile("Bank B");
        Assert.That(Tresor.Markiert.Select(k => k.Name), Is.EquivalentTo(new[] { "Bank B", "Giro", "Schufa" }));
        Assert.That(Fenster.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Name == "Auswahltext").Text, Is.EqualTo("3 ausgewählt"));
        Assert.That(Gibt("In den Papierkorb"), Is.False, "Verzeichnisse nur einzeln");
        Bild("m07-auswahl");
        NichtsRagtHinaus("Auswahl");
        TippZeile("Bank B");
        Tipp("Verschieben nach");
        ((ZielDialog)Haupt.Dialog!).Auswahl = ((ZielDialog)Haupt.Dialog!).Ziele.Single(z => z.Name == "Shopping");
        Tipp("Verschieben");
        Assert.That(Tresor.HatMarkierung, Is.False);
        Assert.That(Zeilen(), Is.EqualTo("Bank A Bank B"));
        Assert.That(BaumAlsText(), Is.EqualTo("Finanzen[Bank A Bank B] Shopping[Giro Schufa] WLAN"));
        HaltenZeile("Bank A");
        Tipp("Mehrere auswählen");
        Zurueck();
        Assert.That((Tresor.HatMarkierung, Mobil.Ort!.Name), Is.EqualTo((false, "Finanzen")));
    }

    private FeldEntwurf Entwurf(string name) => Mobil.Offen!.Entwuerfe.Single(e => e.Bezeichnung == name);
    private TextBox Eingabe(FeldEntwurf e) => Fenster.GetVisualDescendants().OfType<TextBox>().Single(t => t.DataContext == e && t.IsEffectivelyVisible);
    private void Punkte(string feld) => Tipp(Mitte(Fenster.GetVisualDescendants().OfType<Button>().Single(b => b.IsEffectivelyVisible && b.DataContext == Entwurf(feld) && AutomationProperties.GetName(b) == "Funktionen für dieses Feld")));

    [AvaloniaTest]
    public void Bearbeiten_zeigt_nur_Inhalte_und_das_Uebrige_hinter_den_Punkten()
    {
        Geraet(360, 760);
        Beispiel();
        TippZeile("Finanzen");
        TippZeile("Giro");
        Tipp("Bearbeiten");
        Assert.That(Fenster.GetVisualDescendants().OfType<ComboBox>().Any(c => c.IsEffectivelyVisible), Is.False);
        Eingabe(Entwurf("BIC")).Focus();
        Tippen("deutdeff");
        Eingabe(Entwurf("PIN")).Focus();
        Tippen("4711");
        Assert.That(Entwurf("BIC").Wert, Is.EqualTo("DEUTDEFF"));
        Bild("m08-bearbeiten");
        NichtsRagtHinaus("Bearbeiten");

        Punkte("BIC");
        Assert.That(((Feldblatt)Mobil.Blatt!).Stelle, Is.EqualTo("Feld 4 von 8"));
        Entwurf("BIC").Bezeichnung = "Swift";
        Bild("m09-feld");
        NichtsRagtHinaus("Feld");
        Assert.That(Entwurf("Swift").Vorlagenhinweis, Does.Contain("Mehr > Vorlagen"));
        Tipp("Nach oben");
        Tipp("Nach oben");
        Tipp("Fertig");
        Assert.That(Mobil.Offen!.Entwuerfe[1].Bezeichnung, Is.EqualTo("Swift"));

        // Neues Feld: Titel eintippen, ein leeres verschwindet wieder
        Tipp("Feld hinzufügen");
        Zurueck();
        Assert.That(Mobil.Offen.Entwuerfe, Has.Count.EqualTo(8));
        Tipp("Feld hinzufügen");
        Tippen("Eröffnet");
        ((Feldblatt)Mobil.Blatt!).Feld.Typ = new FeldtypWahl(Feldtyp.Datum);
        Tipp("Fertig");
        Eingabe(Entwurf("Eröffnet")).Focus();
        Tippen("11226");
        Tipp("Speichern");
        Assert.That(((FrageDialog)Haupt.Dialog!).Titel, Is.EqualTo("Datum prüfen"));
        Bild("m10-datum");
        Tipp("Korrigieren");
        Eingabe(Entwurf("Eröffnet")).SelectAll();
        Tippen("110226");
        Tipp("Speichern");
        Tipp("Nur in dieser Schublade");
        Assert.That(Mobil.Offen.IstBearbeitung, Is.False);
        Assert.That(Mobil.Offen.Felder[^1].Anzeige, Is.EqualTo("11.02.2026"));

        // Auf ein Feld tippen kopiert nicht, nur das Symbol
        var wert = Fenster.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Text == "DEUTDEFF" && t.IsEffectivelyVisible);
        Tipp(Mitte(wert));
        Assert.That(Zwischenablage.Inhalt, Is.Null);
        Fenster.GetVisualDescendants().OfType<ScrollViewer>().First(s => s.IsEffectivelyVisible && s.Extent.Height > s.Viewport.Height && s.FindAncestorOfType<SchubladeSeite>() is not null).ScrollToEnd();
        Warten();
        Tipp(Mitte(Suchknopf("Kopieren")));
        Assert.That(Zwischenablage.Inhalt, Is.EqualTo("11.02.2026"));
        Bild("m11-kopiert");

        // Zurück mitten im Bearbeiten fragt nach
        Tipp("Bearbeiten");
        Mobil.Offen.NotizenEntwurf = "neu";
        Zurueck();
        Assert.That(((UngespeichertDialog)Haupt.Dialog!).Titel, Is.EqualTo("Änderungen speichern?"));
        Tipp("Verwerfen");
        Assert.That(Mobil.Offen.IstBearbeitung, Is.False);
    }

    [AvaloniaTest]
    public void Favoriten_und_Suche()
    {
        Geraet(360, 760);
        Beispiel();
        Tipp("Favoriten");
        Bild("m12-favoriten-leer");
        Assert.That(Mobil.IstLeer, Is.True);
        Tipp("Tresor");
        TippZeile("Finanzen");
        TippZeile("Giro");
        Tipp("Favorit");
        Assert.That(Mobil.Offen!.IstFavorit, Is.True);
        Tipp("Favoriten");
        Assert.That(Zeilen(), Is.EqualTo("Giro"));
        Assert.That(Gibt("Neu anlegen"), Is.False);
        HaltenZeile("Giro");
        Tipp("Im Verzeichnis zeigen");
        Assert.That((Mobil.Bereich, Mobil.Ort!.Name), Is.EqualTo((Bereich.Tresor, "Finanzen")));
        Tipp("Favoriten");
        TippZeile("Giro");
        Assert.That(Mobil.Schubladenpfad, Is.EqualTo("Test › Finanzen ›"));
        Zurueck();
        Assert.That(Mobil.IstFavoriten, Is.True);
        Zurueck();
        Assert.That(Mobil.IstTresor, Is.True);

        Tipp("Suchen");
        Tippen("schu");
        Bild("m13-suche");
        NichtsRagtHinaus("Suche");
        Tipp("Schufa");
        Assert.That(Mobil.Offen!.Name, Is.EqualTo("Schufa"));
        Zurueck();
        Assert.That(Mobil.IstSuche, Is.True, "zurück zu den Treffern");
        Zurueck();
        Assert.That((Mobil.IstSuche, Tresor.Suchtext), Is.EqualTo((false, "")));
    }

    private static readonly (double, double, string)[] Groessen = [(320, 620, "klein"), (360, 760, "hoch"), (780, 336, "quer"), (712, 1094, "tablet-hoch"), (1280, 752, "tablet-quer")];

    [AvaloniaTest]
    public void Alle_Seiten_passen_in_jeder_Lage()
    {
        Geraet(360, 760, mitTresor: false);
        Bild("m20-start");
        NichtsRagtHinaus("Start");
        Tipp("Mehr");
        Assert.That(Gibt("Anderen Tresor öffnen") || Fenster.GetVisualDescendants().OfType<TextBlock>().Any(t => t.Text == "Anderen Tresor öffnen" && t.IsEffectivelyVisible), Is.True);
        Zurueck();
        Dateien.Pfad = Pfad;
        Tipp("Tresor");
        Tipp("Neuer Tresor …");
        Assert.That(((StartViewModel)Haupt.Inhalt).IstNeu, Is.True);
        foreach (var (b, h, lage) in Groessen)
        {
            (Fenster.Width, Fenster.Height) = (b, h);
            Warten();
            Bild("m20-anlegen-" + lage);
            NichtsRagtHinaus("Anlegen " + lage);
        }
        (Fenster.Width, Fenster.Height) = (360, 760);
        Tipp("Abbrechen");
        TresorSitzung.Erstellen(new DateiSpeicher(Pfad), Passwort).Dispose();
        Haupt.TresorAnzeigen(TresorSitzung.Oeffnen(new DateiSpeicher(Pfad), Passwort), Pfad);
        Warten();
        Beispiel();
        string csv = Path.Combine(Ordner, "x.csv");
        File.WriteAllText(csv, "Titel;Benutzer;Passwort;Bemerkung zum Eintrag\nA;b;c;d\n");
        Dateien.Austauschpfad = csv;
        TippZeile("Finanzen");
        TippZeile("Giro");
        var schublade = Mobil.Offen!;

        void Pruefen(string name, Action zeigen)
        {
            zeigen();
            WartenBis(() => Haupt.Dialog is not null);
            foreach (var (b, h, lage) in Groessen)
            {
                (Fenster.Width, Fenster.Height) = (b, h);
                Warten();
                Bild($"m21-{name}-{lage}");
                NichtsRagtHinaus(name + " " + lage);
            }
            while (Haupt.Dialog is { } d) { d.Schliessen(); Warten(); }
        }
        Pruefen("vorlagen", () => Haupt.VorlagenCommand.Execute(null));
        Pruefen("vorlage", () => _ = Tresor.VorlageBearbeitenAsync(Tresor.Vorlagen[0]));
        _ = Tresor.VorlageBearbeitenAsync(Tresor.Vorlagen[0]);
        (Fenster.Width, Fenster.Height) = (712, 1094);
        Warten();
        var eingaben = Fenster.GetVisualDescendants().OfType<Control>().Where(c => c is TextBox or ComboBox && c.IsEffectivelyVisible && c.DataContext is VorlagenFeldEntwurf).ToList();
        var flaechen = eingaben.Select(c => new Rect(c.TranslatePoint(default, Fenster)!.Value, c.Bounds.Size)).ToList();
        Assert.That(flaechen, Has.Count.GreaterThan(4));
        Assert.That(flaechen.SelectMany((a, i) => flaechen.Skip(i + 1).Where(b => a.Intersects(b))), Is.Empty, "Titel und Typ liegen nicht übereinander");
        Haupt.Dialog!.Schliessen();
        Warten();
        Pruefen("erzeugen", () => _ = schublade.ErzeugenAsync(new FeldEntwurf(Feld.Neu("P", Feldtyp.Passwort), schublade)));
        Pruefen("import", () => Haupt.ImportierenCommand.Execute(null));
        Pruefen("hilfe", () => Haupt.HilfeCommand.Execute(Hilfethema.Kurzanleitung));
        Pruefen("backup", () => Haupt.HilfeCommand.Execute(Hilfethema.Backup));
        foreach (int i in new[] { 0, 1, 2, 3 }) Pruefen("info" + i, () => Mobil.LizenzseiteCommand.Execute(i));
        Pruefen("passwort", () => Haupt.MasterpasswortAendernCommand.Execute(null));
        Pruefen("papierkorb", () => Tresor.PapierkorbOeffnenCommand.Execute(null));
        Pruefen("export", () => Haupt.ExportierenCommand.Execute(Austauschformat.Xml));
        Pruefen("wechseln", () => schublade.VorlageWechselnCommand.Execute(null));
    }

    [AvaloniaTest]
    public void Bereiche_in_jeder_Lage()
    {
        Geraet(360, 760);
        Beispiel();
        TippZeile("Finanzen");
        TippZeile("Giro");
        Mobil.Offen!.BearbeitenCommand.Execute(null);
        Entwurf("IBAN").Wert = Iban.Beispiel; Entwurf("BIC").Wert = "MUSTDEFFXXX"; Entwurf("PIN").Wert = "4711"; Entwurf("Online-Banking").Wert = "https://bank.example";
        Tipp("Speichern");
        foreach (var (b, h, lage) in Groessen)
        {
            (Fenster.Width, Fenster.Height) = (b, h);
            Warten();
            Assert.That(Mobil.IstZweispaltig, Is.EqualTo(lage == "tablet-quer"));
            Bild("m30-schublade-" + lage);
            NichtsRagtHinaus("Schublade " + lage);
            Mobil.Offen!.BearbeitenCommand.Execute(null);
            Bild("m31-bearbeiten-" + lage);
            NichtsRagtHinaus("Bearbeiten " + lage);
            Mobil.FeldfunktionenCommand.Execute(Entwurf("BIC"));
            Bild("m32-feld-" + lage);
            NichtsRagtHinaus("Feld " + lage);
            Tipp("Fertig");
            Tipp("Abbrechen");
            if (!Mobil.IstZweispaltig) Zurueck();
            Bild("m33-verzeichnis-" + lage);
            NichtsRagtHinaus("Verzeichnis " + lage);
            Tipp("Generator");
            Bild("m34-generator-" + lage);
            NichtsRagtHinaus("Generator " + lage);
            Mobil.Generator!.Fortgeschritten = true;
            NichtsRagtHinaus("Generator erweitert " + lage);
            Tipp("Passphrase");
            Bild("m35-passphrase-" + lage);
            NichtsRagtHinaus("Passphrase " + lage);
            Tipp("Mehr");
            Bild("m36-mehr-" + lage);
            NichtsRagtHinaus("Mehr " + lage);
            Tipp("Tresor");
            TippZeile("Giro");
        }
        Application.Current!.RequestedThemeVariant = ThemeVariant.Dark;
        Bild("m37-dunkel-tablet");
        // Zwei Spalten: eine andere antippen, die Liste bleibt stehen
        TippZeile("Schufa");
        Assert.That((Mobil.Offen!.Name, Zeilen()), Is.EqualTo(("Schufa", "Bank A Bank B Giro Schufa")));
        (Fenster.Width, Fenster.Height) = (360, 760);
        Warten();
        Assert.That(Zeilen(), Is.Empty, "gedreht: nur noch die Schublade");
        Bild("m38-dunkel");
        Zurueck();
        Bild("m39-dunkel-liste");
        Tipp("Mehr");
        Bild("m40-dunkel-mehr");
    }

    [AvaloniaTest]
    public void Einstellungen_ueber_Mehr_und_Sperren_raeumt_auf()
    {
        Geraet(360, 760);
        Beispiel();
        TippZeile("Finanzen");
        Tipp("Mehr");
        Tipp("Automatisch sperren");
        Bild("m14-sperrzeit");
        Tipp("Nach 15 Minuten");
        Assert.That((Haupt.SperreNachMinuten, Mobil.SperrzeitText), Is.EqualTo((15, "Nach 15 Minuten")));
        Tipp("Erscheinung");
        Tipp("Dunkel");
        Assert.That(Mobil.ErscheinungText, Is.EqualTo("Dunkel"));
        Tipp("Exportieren");
        Assert.That(((Funktionsblatt)Mobil.Blatt!).Funktionen, Has.Count.EqualTo(3));
        Zurueck();
        Tipp("Generator");
        Tipp("Kopieren");
        Assert.That(Zwischenablage.Inhalt, Is.EqualTo(Mobil.Generator!.Vorschau));
        Haupt.SofortSperren();
        Warten();
        Assert.That((Mobil.Generator, Mobil.Ort, Mobil.Bereich, Mobil.ZeigtStart), Is.EqualTo(((GeneratorDialog?)null, (KnotenViewModel?)null, Bereich.Tresor, true)));
        Assert.That(Mobil.Verzeichnisse.Count + Mobil.Schubladen.Count, Is.Zero);
        Bild("m15-gesperrt");
    }

    [AvaloniaTest]
    public void Bei_offener_Tastatur_bleibt_Platz()
    {
        Geraet(360, 760);
        Beispiel();
        Tipp("Suchen");
        Assert.That(Gibt("Suche beenden"), Is.True);
        bool Leiste() => Fenster.GetVisualDescendants().OfType<Border>().Single(b => b.Name == "Unten").IsEffectivelyVisible;
        Assert.That(Leiste(), Is.True);
        Fenster.Height = 412; // so viel bleibt über der Tastatur
        Warten();
        Assert.That(Leiste(), Is.False);
        Bild("m41-tastatur");
        Fenster.Height = 760;
        Warten();
        Assert.That(Leiste(), Is.True);
    }

    [AvaloniaTest]
    public void Vorlagen_und_Papierkorb_ueber_Funktionen()
    {
        Geraet(360, 760);
        Beispiel();
        Tipp("Mehr");
        Tipp("Vorlagen");
        Tipp("Kreditkarte");
        Assert.That(((Funktionsblatt)Mobil.Blatt!).Titel, Is.EqualTo("Kreditkarte"));
        Bild("m16-vorlagenfunktionen");
        Tipp("Umbenennen");
        ((NameDialog)Haupt.Dialog!).Name = "Karte";
        Assert.That(Haupt.HatSeite, Is.True, "die Seite steht weiter darunter");
        Tipp("Umbenennen");
        Assert.That(Tresor.Vorlagen.Select(v => v.Name), Does.Contain("Karte"));
        Zurueck();
        Tipp("Tresor");
        HaltenZeile("WLAN");
        Tipp("In den Papierkorb");
        Tipp("In den Papierkorb");
        Tipp("Mehr");
        Tipp("Papierkorb");
        Tipp("WLAN");
        Tipp("Wiederherstellen");
        Zurueck();
        Tipp("Tresor");
        Assert.That(Zeilen(), Is.EqualTo("Finanzen Shopping WLAN"));
    }

    [Test]
    public void Jedes_verwendete_Symbol_gibt_es()
    {
        string ordner = TestContext.CurrentContext.TestDirectory;
        while (!File.Exists(Path.Combine(ordner, "YLKM.slnx"))) ordner = Path.GetDirectoryName(ordner)!;
        var genannt = Directory.GetFiles(Path.Combine(ordner, "src", "Ylkm.UI", "Mobil"), "*.axaml")
            .SelectMany(f => System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(f), "Art=\"([a-z]+)\"")).Select(t => t.Groups[1].Value)
            .Concat(System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(Path.Combine(ordner, "src", "Ylkm.UI", "Mobil", "MobilViewModel.cs")), "\", \"([a-z]+)\", (async )?\\(\\)").Select(t => t.Groups[1].Value)).Distinct().ToList();
        Assert.That(genannt, Has.Count.GreaterThan(25));
        Assert.That(genannt.Where(s => !Symbol.Gibt(s)), Is.Empty);
    }
}
