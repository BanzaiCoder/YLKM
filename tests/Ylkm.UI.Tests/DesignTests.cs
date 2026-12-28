using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Ylkm.UI.Dienste;
using Ylkm.UI.ViewModels;

namespace Ylkm.UI.Tests;

public class DesignTests : OberflaechenTest
{
    private static readonly ThemeVariant[] Varianten = [ThemeVariant.Light, ThemeVariant.Dark];

    [SetUp]
    public void Hell() => Application.Current!.RequestedThemeVariant = ThemeVariant.Light;

    private Color Farbe(string name, ThemeVariant variante) =>
        ((ISolidColorBrush)Fenster.FindResource(variante, name)!).Color;

    /// <summary>Kontrastverhältnis nach WCAG 2.</summary>
    private static double Kontrast(Color a, Color b)
    {
        static double Hell(Color f)
        {
            static double K(byte k) { double x = k / 255.0; return x <= 0.04045 ? x / 12.92 : Math.Pow((x + 0.055) / 1.055, 2.4); }
            return 0.2126 * K(f.R) + 0.7152 * K(f.G) + 0.0722 * K(f.B);
        }
        double x = Hell(a), y = Hell(b);
        return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05);
    }

    [AvaloniaTest]
    public void Texte_sind_in_beiden_Erscheinungen_gut_lesbar()
    {
        Starten();
        foreach (var variante in Varianten)
            foreach (var (text, grund) in new[]
                     {
                         ("Nebentext", "Grund"), ("Nebentext", "Flaeche"), ("Nebentext", "Auswahlflaeche"),
                         ("Verzeichnisfarbe", "Flaeche"), ("Verzeichnisfarbe", "Grund"), ("Verzeichnisfarbe", "Auswahlflaeche"),
                         ("Verzeichnisfarbe", "Zielflaeche"), ("Verzeichnisfarbe", "TreeViewItemBackgroundPointerOver"),
                         ("Achtung", "Flaeche"), ("Tresorname", "Flaeche"), ("Tresorname", "Grund"),
                         ("Warnung", "Flaeche"), ("Warnung", "Warnflaeche"), ("TextControlPlaceholderForeground", "TextControlBackground"),
                     })
                Assert.That(Kontrast(Farbe(text, variante), Farbe(grund, variante)), Is.GreaterThanOrEqualTo(4.5), $"{variante}: {text} auf {grund}");
    }

    [AvaloniaTest]
    public void Eingabefelder_haben_denselben_grauen_Rahmen_wie_die_Karte()
    {
        StartenMitTresor();
        Anlegen("Konto", false, "Bankverbindung");
        foreach (var variante in Varianten)
        {
            Application.Current!.RequestedThemeVariant = variante;
            Warten();
            var felder = Fenster.GetVisualDescendants().OfType<TextBox>().Where(t => t.IsEffectivelyVisible && !t.IsFocused && t.FindAncestorOfType<ComboBox>() is null).ToList();
            Assert.That(felder, Has.Count.GreaterThan(5));
            foreach (var feld in felder)
                Assert.That(((ISolidColorBrush)feld.BorderBrush!).Color, Is.EqualTo(Farbe("Linie", variante)));
            Assert.That(Farbe("ComboBoxBorderBrush", variante), Is.EqualTo(Farbe("Linie", variante)));
        }
    }

    [AvaloniaTest]
    public void Verzeichnisse_sind_farblich_abgesetzt()
    {
        StartenMitTresor();
        Anlegen("Banken", true);
        Anlegen("Girokonto", false);
        TextBlock Zeilentext(string name) => Fenster.GetVisualDescendants().OfType<TreeView>().Single().GetVisualDescendants().OfType<TextBlock>().Single(t => t.Text == name);
        foreach (var variante in Varianten)
        {
            Application.Current!.RequestedThemeVariant = variante;
            Warten();
            Assert.That(((ISolidColorBrush)Zeilentext("Banken").Foreground!).Color, Is.EqualTo(Farbe("Verzeichnisfarbe", variante)));
            Assert.That(((ISolidColorBrush)Zeilentext("Girokonto").Foreground!).Color, Is.Not.EqualTo(Farbe("Verzeichnisfarbe", variante)));
        }
    }

    [AvaloniaTest]
    public void Titel_nennt_Name_Architektur_und_Version()
    {
        Starten();
        Assert.That(Fenster.Title, Does.Match(@"^Your Local Key Manager \((x64|arm64)\) v\d+\.\d+(\.\d+)?$"));
    }

    [AvaloniaTest]
    public void Tresorname_ist_auf_Startseite_und_im_Tresor_fett_und_farbig()
    {
        void Pruefen()
        {
            var name = Fenster.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Name == "Tresortitel" && t.IsEffectivelyVisible);
            foreach (var variante in Varianten)
            {
                Application.Current!.RequestedThemeVariant = variante;
                Warten();
                Assert.That(name.FontWeight, Is.EqualTo(FontWeight.Bold));
                Assert.That(((ISolidColorBrush)name.Foreground!).Color, Is.EqualTo(Farbe("Tresorname", variante)));
            }
        }
        StartenMitTresor();
        Pruefen();
        Haupt.SperrenCommand.Execute(null);
        WartenBis(() => Haupt.Inhalt is StartViewModel);
        Pruefen();
    }

    [AvaloniaTest]
    public void Jeder_Knopf_bekommt_unter_der_Maus_einen_blauen_Rahmen()
    {
        StartenMitTresor();
        Anlegen("Konto", false, "Bankverbindung");
        foreach (var variante in Varianten)
        {
            Application.Current!.RequestedThemeVariant = variante;
            Warten();
            var knoepfe = Fenster.GetVisualDescendants().OfType<Button>()
                .Where(b => b.GetType() == typeof(Button) && b.IsEffectivelyVisible && b.IsEffectivelyEnabled && b.TemplatedParent is null).ToList();
            Assert.That(knoepfe, Has.Count.GreaterThan(8));
            foreach (var knopf in knoepfe)
            {
                knopf.BringIntoView();
                Warten();
                Fenster.MouseMove(knopf.TranslatePoint(new Point(knopf.Bounds.Width / 2, knopf.Bounds.Height / 2), Fenster)!.Value);
                Warten();
                if (!knopf.IsPointerOver) continue; // unter dem Rand des sichtbaren Bereichs
                var rahmen = knopf.GetVisualDescendants().OfType<Avalonia.Controls.Presenters.ContentPresenter>().First();
                var erwartet = knopf.Classes.Contains("accent") ? "AccentButtonBorderBrushPointerOver" : "Ziellinie";
                Assert.That(((ISolidColorBrush)rahmen.BorderBrush!).Color, Is.EqualTo(Farbe(erwartet, variante)), $"{variante}: {knopf.Content} {knopf.Classes}");
                Assert.That(rahmen.BorderThickness.Left, Is.GreaterThan(0), $"{variante}: {knopf.Content} {knopf.Classes}");
            }
        }
    }

    [AvaloniaTest]
    public void Knoepfe_zum_Anlegen_stehen_fest_ueber_dem_Papierkorb()
    {
        StartenMitTresor();
        for (int i = 0; i < 40; i++) { Tresor.Auswahl = null; Anlegen($"Verzeichnis {i:00}", true); }
        double Oben(Visual v) => v.TranslatePoint(new Point(0, 0), Fenster)!.Value.Y;
        var papierkorb = Fenster.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "PapierkorbKnopf");
        var baum = Fenster.GetVisualDescendants().OfType<Panel>().Single(p => p.Name == "Baumflaeche");
        Assert.That(Oben(Knopf("+ Verzeichnis")), Is.GreaterThanOrEqualTo(Oben(baum) + baum.Bounds.Height));
        Assert.That(Oben(papierkorb), Is.GreaterThan(Oben(Knopf("+ Schublade")) + Knopf("+ Schublade").Bounds.Height));
        Bild("62-langes-verzeichnis");
    }

    [AvaloniaTest]
    public void Verschobenes_Feld_bleibt_markiert_bis_woanders_geklickt_wird()
    {
        StartenMitTresor();
        Haupt.VorlagenCommand.Execute(null);
        WartenBis(() => Haupt.Dialog is VorlagenDialog);
        var liste = (VorlagenDialog)Haupt.Dialog!;
        liste.BearbeitenCommand.Execute(liste.Eintraege.First(v => v.Name == "Bankverbindung"));
        WartenBis(() => Haupt.Dialog is VorlageBearbeitenDialog);
        var felder = ((VorlageBearbeitenDialog)Haupt.Dialog!).Felder;
        var feld = felder[1];

        Button Pfeil(bool hoch) => Fenster.GetVisualDescendants().OfType<Button>()
            .Single(b => b.DataContext == feld && b.Command == (hoch ? feld.NachObenCommand : feld.NachUntenCommand));
        void Druecken(bool hoch)
        {
            var ort = Pfeil(hoch).TranslatePoint(new Point(8, 8), Fenster)!.Value;
            Fenster.MouseDown(ort, Avalonia.Input.MouseButton.Left);
            Fenster.MouseUp(ort, Avalonia.Input.MouseButton.Left);
            Warten();
        }
        Druecken(hoch: false);
        Assert.That(felder.IndexOf(feld), Is.EqualTo(2));
        Assert.That((feld.ZuletztRunter, feld.ZuletztHoch), Is.EqualTo((true, false)));
        Druecken(hoch: true);
        Assert.That((feld.ZuletztRunter, feld.ZuletztHoch), Is.EqualTo((false, true)));
        Assert.That(felder.Count(f => f.IstVerschoben), Is.EqualTo(1));
        foreach (var variante in Varianten)
        {
            Application.Current!.RequestedThemeVariant = variante;
            Warten();
            var blau = Farbe("Ziellinie", variante);
            Color Rand(Control c, string teil) => ((ISolidColorBrush)c.GetVisualDescendants().OfType<Border>().First(b => b.Name == teil).BorderBrush!).Color;
            Assert.That(Rand(Fenster.GetVisualDescendants().OfType<TextBox>().First(t => t.DataContext == feld), "PART_BorderElement"), Is.EqualTo(blau));
            Assert.That(Rand(Fenster.GetVisualDescendants().OfType<ComboBox>().First(t => t.DataContext == feld), "Background"), Is.EqualTo(blau));
            Bild("63-verschoben-" + variante);
        }
        var titel = Fenster.GetVisualDescendants().OfType<TextBlock>().First(t => t.IsEffectivelyVisible && t.Classes.Contains("titel") && t.DataContext is VorlageBearbeitenDialog);
        var frei = titel.TranslatePoint(new Point(5, 5), Fenster)!.Value;
        Fenster.MouseDown(frei, Avalonia.Input.MouseButton.Left);
        Fenster.MouseUp(frei, Avalonia.Input.MouseButton.Left);
        Warten();
        Assert.That(felder.Any(f => f.IstVerschoben), Is.False);
    }

    [AvaloniaTest]
    public void Fensterlage_und_Trennlinie_werden_gemerkt()
    {
        StartenMitTresor();
        Fenster.Position = new PixelPoint(30, 40);
        (Fenster.Width, Fenster.Height) = (1000, 650);
        Warten();
        Ziehen(new Point(342, 400), new Point(402, 400));
        Loslassen(new Point(402, 400));
        Fenster.Close();
        Warten();

        var gemerkt = Einstellungen.Laden(Path.Combine(Ordner, "einstellungen.json"));
        Assert.That(gemerkt.Fenster, Is.EqualTo(new Fensterlage(30, 40, 1000, 650, false)));
        Assert.That(gemerkt.Verzeichnisbreite, Is.EqualTo(400).Within(8));

        Starten(Pfad);
        Assert.That(Fenster.Position, Is.EqualTo(new PixelPoint(30, 40)));
        Assert.That(Fenster.ClientSize, Is.EqualTo(new Size(1000, 650)));
        Tippen(Passwort);
        Taste(Avalonia.Input.Key.Enter);
        WartenBis(() => Haupt.Inhalt is TresorViewModel);
        Assert.That(Fenster.GetVisualDescendants().OfType<Panel>().Single(p => p.Name == "Baumflaeche").Bounds.Width, Is.EqualTo(gemerkt.Verzeichnisbreite).Within(1));
    }

    [AvaloniaTest]
    public void Fenster_landet_nie_ausserhalb_der_Bildschirme()
    {
        // etwa nachdem ein zweiter Monitor abgesteckt wurde
        Merken(new Fensterlage(9000, -500, 1200, 700, false));
        Starten();
        Assert.That(Fenster.WindowStartupLocation, Is.EqualTo(WindowStartupLocation.CenterScreen));
        Assert.That(Fenster.ClientSize, Is.EqualTo(new Size(1200, 700)));
    }

    [AvaloniaTest]
    public void Einstellungen_aus_Passworttresor_werden_einmalig_uebernommen()
    {
        string frueher = Path.Combine(Ordner, "alt", "einstellungen.json"), neu = Path.Combine(Ordner, "neu", "einstellungen.json");
        var alt = Einstellungen.Laden(frueher);
        (alt.LetzterTresor, alt.Erscheinung, alt.SperreNachMinuten) = ("C:/x.tresor", Erscheinung.Dunkel, 15);
        alt.Speichern();
        var uebernommen = Einstellungen.LadenMitUebernahme(neu, frueher);
        Assert.That((uebernommen.LetzterTresor, uebernommen.Erscheinung, uebernommen.SperreNachMinuten), Is.EqualTo(("C:/x.tresor", Erscheinung.Dunkel, 15)));
        uebernommen.Erscheinung = Erscheinung.Hell;
        uebernommen.Speichern();
        Assert.That(Einstellungen.LadenMitUebernahme(neu, frueher).Erscheinung, Is.EqualTo(Erscheinung.Hell));
        Assert.That(Einstellungen.Laden(frueher).Erscheinung, Is.EqualTo(Erscheinung.Dunkel));
    }

    private void Merken(Fensterlage lage)
    {
        var einstellungen = Einstellungen.Laden(Path.Combine(Ordner, "einstellungen.json"));
        einstellungen.Fenster = lage;
        einstellungen.Speichern();
    }

    /// <summary>Nur für die Durchsicht der Bilder; prüft nebenbei, dass bei Mindestgröße nichts abgeschnitten ist.</summary>
    [AvaloniaTest]
    public void Skalierungen([Values(1.0, 1.25, 2.0)] double skalierung, [Values] bool dunkel)
    {
        StartenMitTresor();
        Application.Current!.RequestedThemeVariant = dunkel ? ThemeVariant.Dark : ThemeVariant.Light;
        (Fenster.Width, Fenster.Height) = (Fenster.MinWidth, Fenster.MinHeight);
        Fenster.SetRenderScaling(skalierung);
        Anlegen("Banken", true);
        Anlegen("Girokonto", false, "Bankverbindung");
        Tresor.Schublade!.Entwuerfe[0].Wert = "Sparkasse";
        Tresor.Schublade.Entwuerfe[2].Wert = "DE89 3704 0044 0532 0130 00";
        Tresor.Schublade.Entwuerfe[4].Wert = "https://bank.example/ein/ziemlich/langer/pfad/zur/anmeldung?mit=parametern&und=noch-mehr";
        Tresor.Schublade.Entwuerfe[6].Wert = "0042";
        Warten();
        string name = $"5{(dunkel ? 1 : 0)}-{skalierung * 100:0}";
        Bild(name + "-bearbeiten");
        Klick("Speichern");
        Tresor.Auswahl = null;
        Warten();
        Anlegen("Privat", true);
        Tresor.Auswahl = Knoten("Girokonto");
        Warten();
        Bild(name + "-ansicht");
        foreach (var knopf in Fenster.GetVisualDescendants().OfType<Button>().Where(b => b.IsEffectivelyVisible))
        {
            double rechts = knopf.TranslatePoint(new Point(knopf.Bounds.Width, 0), Fenster)!.Value.X;
            Assert.That(rechts, Is.LessThanOrEqualTo(Fenster.ClientSize.Width), knopf.Content?.ToString());
        }
    }
}
