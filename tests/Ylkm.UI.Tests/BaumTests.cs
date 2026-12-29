using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Input;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Ylkm.Core;
using Ylkm.Core.Speicherung;
using Ylkm.UI.ViewModels;
using Ylkm.UI.Views;

namespace Ylkm.UI.Tests;

public class BaumTests : OberflaechenTest
{
    [SetUp]
    public void Neu()
    {
        Avalonia.Application.Current!.RequestedThemeVariant = ThemeVariant.Light;
    }

    /// <summary>Banken[Girokonto Sparbuch] Privat[Foren[Forum]] Notfall</summary>
    private void Beispiel()
    {
        StartenMitTresor();
        Anlegen("Banken", true);
        Anlegen("Girokonto", false);
        Anlegen("Sparbuch", false); // neben die gewählte Schublade
        Tresor.Auswahl = null;
        Warten();
        Anlegen("Privat", true);
        Anlegen("Foren", true);
        Anlegen("Forum", false);
        Tresor.Auswahl = null;
        Warten();
        Anlegen("Notfall", false);
        Assert.That(BaumAlsText(), Is.EqualTo("Banken[Girokonto Sparbuch] Privat[Foren[Forum]] Notfall"));
    }

    private string GespeicherterBaum()
    {
        using var sitzung = TresorSitzung.Oeffnen(new DateiSpeicher(Pfad), Passwort);
        return BaumAlsText(new TresorViewModel(Haupt, sitzung, Pfad).Baum);
    }

    [AvaloniaTest]
    public void Anlegen_speichert_sofort_und_uebersteht_Sperren()
    {
        Beispiel();
        string vorher = BaumAlsText();
        Bild("05-baum-hell");
        Avalonia.Application.Current!.RequestedThemeVariant = ThemeVariant.Dark;
        Bild("06-baum-dunkel");
        Klick("Sperren");
        Bild("07-gesperrt-dunkel");
        Tippen(Passwort);
        Taste(Key.Enter);
        WartenBis(() => Haupt.Inhalt is TresorViewModel);
        Assert.That(BaumAlsText(), Is.EqualTo(vorher));
    }

    [AvaloniaTest]
    public void Umbenennen_mit_F2()
    {
        Beispiel();
        Tresor.Auswahl = Knoten("Girokonto");
        Warten();
        ((TresorView)Fenster.GetVisualDescendants().First(v => v is TresorView)).BaumFokussieren();
        Taste(Key.F2);
        Taste(Key.A, RawInputModifiers.Control);
        Tippen("Hausbank"); // alter Name ist markiert und wird ersetzt
        Bild("08-umbenennen");
        Taste(Key.Enter);
        Assert.That(BaumAlsText(), Does.StartWith("Banken[Hausbank Sparbuch]"));
        Taste(Key.F2); // der Fokus ist zurück im Baum
        Assert.That(Haupt.Dialog, Is.InstanceOf<NameDialog>());
        Taste(Key.Escape);
        Assert.That(Haupt.Dialog, Is.Null);
    }

    [AvaloniaTest]
    public void Loeschen_Papierkorb_und_Wiederherstellen()
    {
        Beispiel();
        string vorher = BaumAlsText();
        Tresor.Auswahl = Knoten("Privat");
        Warten();
        Tresor.LoeschenCommand.Execute(null);
        Warten();
        Bild("09-loeschen");
        Taste(Key.Escape);
        Assert.That(BaumAlsText(), Is.EqualTo(vorher));

        Tresor.LoeschenCommand.Execute(null);
        Warten();
        Klick("In den Papierkorb");
        Assert.That(BaumAlsText(), Is.EqualTo("Banken[Girokonto Sparbuch] Notfall"));
        Assert.That(Tresor.PapierkorbText, Is.EqualTo("Papierkorb (1)"));
        Assert.That(Tresor.Auswahl, Is.Null);

        Klick("Papierkorb (1)");
        Bild("10-papierkorb");
        Klick("Endgültig löschen");
        Taste(Key.Enter); // Vorgabe ist "Abbrechen"
        Assert.That(Haupt.Dialog, Is.InstanceOf<PapierkorbDialog>());
        Klick("Wiederherstellen");
        Klick("Schließen");
        Assert.That(BaumAlsText(), Is.EqualTo("Banken[Girokonto Sparbuch] Privat[Foren[Forum]] Notfall"));

        Tresor.Auswahl = Knoten("Notfall");
        Tresor.LoeschenCommand.Execute(null);
        Warten();
        Klick("In den Papierkorb");
        Klick("Papierkorb (1)");
        Klick("Papierkorb leeren");
        Fenster.GetVisualDescendants().OfType<Button>().Last(b => b.Content as string == "Papierkorb leeren" && b.IsEffectivelyVisible).Command!.Execute(null);
        Warten();
        Assert.That(Tresor.Papierkorb, Is.Empty);
    }

    [AvaloniaTest]
    public void Verschieben_ueber_die_Zielauswahl()
    {
        Beispiel();
        Tresor.Auswahl = Knoten("Foren");
        Tresor.VerschiebenNachCommand.Execute(null);
        Warten();
        var dialog = (ZielDialog)Haupt.Dialog!;
        Assert.That(dialog.Ziele.Select(z => z.Name), Is.EqualTo(new[] { "Oberste Ebene", "Banken", "Privat" }));
        dialog.Auswahl = dialog.Ziele[1];
        Bild("11-verschieben");
        Klick("Verschieben");
        Assert.That(BaumAlsText(), Is.EqualTo("Banken[Foren[Forum] Girokonto Sparbuch] Privat Notfall"));
        Assert.That(Tresor.Auswahl!.Name, Is.EqualTo("Foren"));
    }

    [AvaloniaTest]
    public void Ziehen_mit_der_Maus()
    {
        Beispiel();

        // Schublade in ein Verzeichnis
        var ziel = Zeile("Foren");
        Ziehen(Zeile("Notfall"), ziel);
        Assert.That(Knoten("Foren").ZielHinein, Is.True);
        Bild("12-ziehen-hinein");
        Loslassen(ziel);
        Assert.That(BaumAlsText(), Is.EqualTo("Banken[Girokonto Sparbuch] Privat[Foren[Forum Notfall]]"));
        Assert.That(Knoten("Foren").Ziel, Is.Null);

        // Reihenfolge der Schubladen
        ziel = Zeile("Girokonto", 0.2);
        Ziehen(Zeile("Sparbuch"), ziel);
        Bild("13-ziehen-davor");
        Loslassen(ziel);
        Assert.That(BaumAlsText(), Does.StartWith("Banken[Sparbuch Girokonto]"));
        ziel = Zeile("Girokonto", 0.8);
        Ziehen(Zeile("Sparbuch"), ziel);
        Loslassen(ziel);
        Assert.That(BaumAlsText(), Does.StartWith("Banken[Girokonto Sparbuch]"));

        // Reihenfolge der Verzeichnisse
        ziel = Zeile("Banken", 0.1);
        Ziehen(Zeile("Privat"), ziel);
        Loslassen(ziel);
        Assert.That(BaumAlsText(), Is.EqualTo("Privat[Foren[Forum Notfall]] Banken[Girokonto Sparbuch]"));

        // Auf die freie Fläche: oberste Ebene
        ziel = new Point(150, 560);
        Ziehen(Zeile("Foren"), ziel);
        Loslassen(ziel);
        Assert.That(BaumAlsText(), Is.EqualTo("Privat Banken[Girokonto Sparbuch] Foren[Forum Notfall]"));
        Assert.That(GespeicherterBaum(), Is.EqualTo(BaumAlsText()));
    }

    [AvaloniaTest]
    public void Ungueltiges_Ziehen_und_Escape_aendern_nichts()
    {
        Beispiel();
        string vorher = BaumAlsText();
        var ziel = Zeile("Foren");
        Ziehen(Zeile("Privat"), ziel); // in sich selbst
        Loslassen(ziel);
        Assert.That(BaumAlsText(), Is.EqualTo(vorher));

        ziel = new Point(800, 300); // außerhalb des Baums
        Ziehen(Zeile("Notfall"), ziel);
        Loslassen(ziel);
        Assert.That(BaumAlsText(), Is.EqualTo(vorher));

        ziel = Zeile("Banken");
        Ziehen(Zeile("Notfall"), ziel);
        Taste(Key.Escape);
        Loslassen(ziel);
        Assert.That(BaumAlsText(), Is.EqualTo(vorher));
    }

    [AvaloniaTest]
    public void Rechtsklick_waehlt_die_Zeile_und_oeffnet_das_Menue()
    {
        Beispiel();
        var ort = Zeile("Girokonto");
        Fenster.MouseDown(ort, MouseButton.Right);
        Fenster.MouseUp(ort, MouseButton.Right);
        Warten();
        var menue = Fenster.GetVisualDescendants().OfType<TreeView>().Single().ContextMenu!;
        Assert.That(menue.IsOpen, Is.True);
        Assert.That(Tresor.Auswahl!.Name, Is.EqualTo("Girokonto"));
        Assert.That(menue.Items.OfType<MenuItem>().Count(m => m.IsVisible), Is.EqualTo(9));
        Bild("14-menue");
        menue.Close();

        Fenster.MouseDown(new Point(150, 560), MouseButton.Right);
        Fenster.MouseUp(new Point(150, 560), MouseButton.Right);
        Warten();
        Assert.That(Tresor.Auswahl, Is.Null);
        Assert.That(menue.Items.OfType<MenuItem>().Count(m => m.IsVisible), Is.EqualTo(2));
    }

    [AvaloniaTest]
    public void Aenderung_von_aussen_fragt_nach()
    {
        Beispiel();
        using (var smartphone = TresorSitzung.Oeffnen(new DateiSpeicher(Pfad), Passwort))
            smartphone.Speichern();
        Tresor.Auswahl = null;
        Warten();
        Taste(Key.N, RawInputModifiers.Control);
        Tippen("Neu");
        Taste(Key.Enter);
        Assert.That(Haupt.Dialog, Is.InstanceOf<FrageDialog>());
        Bild("15-konflikt");
        Klick("Abbrechen");
        Assert.That(Tresor.HatSpeicherfehler, Is.True);
        Bild("16-nicht-gespeichert");
        Klick("Erneut speichern");
        Klick("Überschreiben");
        Assert.That(Tresor.HatSpeicherfehler, Is.False);
        Assert.That(GespeicherterBaum(), Does.EndWith("Notfall Neu"));
    }

    [AvaloniaTest]
    public void Trennlinie_laesst_sich_verschieben()
    {
        StartenMitTresor();
        var flaeche = Fenster.GetVisualDescendants().OfType<Panel>().Single(p => p.Name == "Baumflaeche");
        Assert.That(flaeche.Bounds.Width, Is.EqualTo(340));
        Ziehen(new Point(342, 400), new Point(442, 400));
        Loslassen(new Point(442, 400));
        Assert.That(flaeche.Bounds.Width, Is.EqualTo(440).Within(8));
    }

    [AvaloniaTest]
    public void Schliessen_sperrt_den_Tresor()
    {
        Beispiel();
        var tresor = Tresor;
        Fenster.Close();
        Warten();
        Assert.That(tresor.IstGesperrt, Is.True);
        Assert.That(Fenster.IsVisible, Is.False);
    }

    [AvaloniaTest]
    public void Schliessen_warnt_vor_Datenverlust()
    {
        Beispiel();
        File.Delete(Pfad);
        Directory.CreateDirectory(Pfad); // Speichern muss scheitern
        Anlegen("Verloren", false);
        Assert.That(Tresor.HatSpeicherfehler, Is.True);
        Fenster.Close();
        Warten();
        Assert.That(Fenster.IsVisible, Is.True);
        Klick("Abbrechen");
        Assert.That(Tresor.IstGesperrt, Is.False);
        Fenster.Close();
        Warten();
        Klick("Ohne Speichern schließen");
        Assert.That(Fenster.IsVisible, Is.False);
    }
}
