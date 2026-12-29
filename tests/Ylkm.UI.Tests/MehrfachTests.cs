using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Input;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Ylkm.UI.ViewModels;

namespace Ylkm.UI.Tests;

public class MehrfachTests : OberflaechenTest
{
    [SetUp]
    public void Dunkel() => Application.Current!.RequestedThemeVariant = ThemeVariant.Dark;

    [TearDown]
    public void Hell() => Application.Current!.RequestedThemeVariant = ThemeVariant.Light;

    private void Klicken(Point ort, RawInputModifiers zusatz = RawInputModifiers.None, MouseButton taste = MouseButton.Left)
    {
        Fenster.MouseDown(ort, taste, zusatz);
        Fenster.MouseUp(ort, taste, zusatz);
        Warten();
    }

    private void Verzeichnis(string name, string? ort = null) { Waehlen(ort); Anlegen(name, true); }
    private void Lade(string name, string? ort = null, string? vorlage = null) { Waehlen(ort); Anlegen(name, false, vorlage); Klick("Abbrechen"); }
    private void Waehlen(string? name) { Tresor.Auswahl = name is null ? null : Knoten(name); Warten(); }
    private string Markiert => string.Join(" ", Tresor.Markiert.Select(k => k.Name));

    /// <summary>Der Baum aus dem Beispiel des Auftraggebers.</summary>
    private void Beispiel()
    {
        StartenMitTresor();
        Fenster.Height = 900; // alles ohne Bildlauf sichtbar
        Warten();
        Verzeichnis("Finanzen"); Verzeichnis("Bank A", "Finanzen"); Verzeichnis("Bank B", "Finanzen");
        Lade("Giro", "Bank A"); Lade("Depot", "Bank B"); Lade("Schufa", "Finanzen");
        Verzeichnis("Verwaltung"); Verzeichnis("Zoll", "Verwaltung"); Verzeichnis("Steuern", "Verwaltung"); Verzeichnis("Gemeinde", "Verwaltung"); Lade("Pliening", "Gemeinde");
        Verzeichnis("Versorger"); Verzeichnis("Strom", "Versorger"); Verzeichnis("Gas", "Versorger");
        Verzeichnis("Shopping"); Lade("Laden", "Shopping"); Verzeichnis("Domains"); Lade("Domain", "Domains");
        Lade("SEDO"); Lade("Zuletzt");
        Knoten("Shopping").IstAufgeklappt = Knoten("Domains").IstAufgeklappt = false;
        Waehlen("Schufa");
    }

    private string Linien() => string.Join(" ", Fenster.GetVisualDescendants().OfType<Border>()
        .Where(b => b.Classes.Contains("trennlinie") && b.IsEffectivelyVisible).Select(b => ((KnotenViewModel)b.DataContext!).Name));

    [AvaloniaTest]
    public void Linien_trennen_die_Ebenen_und_wandern_mit()
    {
        Beispiel();
        Assert.That(Linien(), Is.EqualTo("Schufa Verwaltung Versorger Shopping Domains SEDO"));
        Bild("90-linien-dunkel");
        Application.Current!.RequestedThemeVariant = ThemeVariant.Light;
        Bild("91-linien-hell");

        Knoten("Finanzen").IstAufgeklappt = false;
        Warten();
        Assert.That(Linien(), Is.EqualTo("Verwaltung Versorger Shopping Domains SEDO"));
        var linie = Fenster.GetVisualDescendants().OfType<Border>().First(b => b.Classes.Contains("trennlinie") && b.IsEffectivelyVisible);
        Assert.That(linie.TranslatePoint(default, Fenster)!.Value.Y, Is.EqualTo(Zeile("Verwaltung", 0).Y).Within(2));
        Bild("92-linien-zugeklappt");

        Klicken(Zeile("SEDO"));
        Taste(Key.Delete);
        Klick("In den Papierkorb");
        Assert.That(Linien(), Does.EndWith("Domains Zuletzt"));
    }

    [AvaloniaTest]
    public void Mehrere_Verzeichnisse_und_Schubladen_ziehen()
    {
        Beispiel();
        Klicken(Zeile("Bank A"));
        Klicken(Zeile("Zoll"), RawInputModifiers.Control);
        Klicken(Zeile("SEDO"), RawInputModifiers.Control);
        Assert.That(Markiert, Is.EqualTo("Bank A Zoll SEDO"));
        Ziehen(Zeile("Zoll"), Zeile("Versorger"));
        Bild("93-mehrere-ziehen");
        Loslassen(Zeile("Versorger"));
        Assert.That(BaumAlsText(), Is.EqualTo("Finanzen[Bank B[Depot] Schufa] Verwaltung[Steuern Gemeinde[Pliening]] "
            + "Versorger[Strom Gas Bank A[Giro] Zoll SEDO] Shopping[Laden] Domains[Domain] Zuletzt"));
        Assert.That(Markiert, Is.EqualTo("Bank A Zoll SEDO"), "bleibt markiert");
        Bild("94-mehrere-gezogen");

        // In ein markiertes Verzeichnis geht es nicht
        Ziehen(Zeile("SEDO"), Zeile("Giro"));
        Loslassen(Zeile("Giro"));
        Assert.That(Knoten("SEDO").Eltern!.Name, Is.EqualTo("Versorger"));

        Klicken(Zeile("Zoll"));
        Assert.That((Markiert, Tresor.Auswahl!.Name), Is.EqualTo(("", "Zoll")), "einfacher Klick auf Markiertes");
    }

    [AvaloniaTest]
    public void Ziehen_mit_Strg_kopiert()
    {
        Beispiel();
        var ziel = Zeile("Gas");
        var start = Zeile("Gemeinde");
        Fenster.MouseDown(start, MouseButton.Left, RawInputModifiers.Control);
        for (int i = 1; i <= 5; i++) Fenster.MouseMove(start + (ziel - start) * (i / 5.0), RawInputModifiers.LeftMouseButton | RawInputModifiers.Control);
        Warten();
        Bild("95-strg-ziehen");
        Fenster.MouseUp(ziel, MouseButton.Left, RawInputModifiers.Control);
        Warten();
        Assert.That(BaumAlsText(), Does.Contain("Gemeinde[Pliening]] Versorger[Strom Gas[Gemeinde[Pliening]]]"));
        Assert.That(Tresor.Auswahl!.Eltern!.Name, Is.EqualTo("Gas"));
        Assert.That(Markiert, Is.Empty);
    }

    [AvaloniaTest]
    public void Kopieren_und_Verschieben_ueber_Tasten_und_Dialog()
    {
        Beispiel();
        Waehlen("Bank A");
        Tresor.KopierenCommand.Execute(null);
        Warten();
        Assert.That(BaumAlsText(), Does.StartWith("Finanzen[Bank A[Giro] Bank A_01[Giro] Bank B"));

        Klicken(Zeile("SEDO"));
        Klicken(Zeile("Zuletzt"), RawInputModifiers.Shift);
        Taste(Key.D, RawInputModifiers.Control);
        Assert.That(BaumAlsText(), Does.EndWith("SEDO SEDO_01 Zuletzt Zuletzt_01"));
        Assert.That(Markiert, Is.EqualTo("SEDO_01 Zuletzt_01"));

        Klicken(Zeile("Steuern"), RawInputModifiers.Control);
        Bild("96-gemischt");
        Klick("Verschieben nach …");
        var dialog = (ZielDialog)Haupt.Dialog!;
        Assert.That(dialog.Ziele.Select(z => z.Name), Has.No.Member("Steuern").And.Member("Gas"));
        Bild("97-zieldialog");
        dialog.Auswahl = dialog.Ziele.Single(z => z.Name == "Gas");
        Klick("Verschieben");
        Assert.That(BaumAlsText(), Does.Contain("Gas[Steuern SEDO_01 Zuletzt_01]"));

        Klick("Kopieren nach …");
        dialog = (ZielDialog)Haupt.Dialog!;
        dialog.Auswahl = dialog.Ziele[0];
        Klick("Kopieren");
        Assert.That(BaumAlsText(), Does.EndWith("Steuern SEDO Zuletzt SEDO_01 Zuletzt_01").And.Contain("Gas[Steuern SEDO_01 Zuletzt_01]"));
    }

    [AvaloniaTest]
    public void Umschalt_Klick_nimmt_Verzeichnisse_nur_mit_wenn_eines_angeklickt_wurde()
    {
        Beispiel();
        Klicken(Zeile("Giro"));
        Klicken(Zeile("Schufa"), RawInputModifiers.Shift);
        Assert.That(Markiert, Is.EqualTo("Giro Depot Schufa"));
        Klicken(Zeile("Bank B"));
        Klicken(Zeile("Verwaltung"), RawInputModifiers.Shift);
        Assert.That(Markiert, Is.EqualTo("Bank B Depot Schufa Verwaltung"));
    }

    [AvaloniaTest]
    public void Bearbeiten_im_Rechtsklickmenue()
    {
        Beispiel();
        Klicken(Zeile("Giro"), taste: MouseButton.Right);
        Bild("98-menue");
        var menue = Fenster.GetVisualDescendants().OfType<TreeView>().Single().ContextMenu!;
        var eintraege = menue.Items.OfType<MenuItem>().Where(m => m.IsVisible).ToList();
        int stelle = eintraege.FindIndex(m => m.Header as string == "Bearbeiten");
        Assert.That(eintraege[stelle + 1].Command, Is.SameAs(Tresor.UmbenennenCommand));
        eintraege[stelle].Command!.Execute(null);
        menue.Close();
        Warten();
        Assert.That(Tresor.Schublade!.IstBearbeitung, Is.True);
        Bild("99-bearbeiten");
        Klick("Abbrechen");
        Klicken(Zeile("Gas"), taste: MouseButton.Right);
        Assert.That(menue.Items.OfType<MenuItem>().Single(m => m.Header as string == "Bearbeiten").IsVisible, Is.False);
    }

    [AvaloniaTest]
    public void Vorlage_umbenennen()
    {
        StartenMitTresor();
        var (alt, andere) = (Tresor.Vorlagen[0], Tresor.Vorlagen[1].Name);
        Lade("X", vorlage: alt.Name);
        Assert.That(Tresor.Schublade!.Angaben, Does.Contain(alt.Name));

        var liste = new VorlagenDialog(Tresor);
        _ = Haupt.ZeigenAsync(liste);
        Warten();
        liste.UmbenennenCommand.Execute(liste.Eintraege[0]);
        Warten();
        Bild("100-vorlage-umbenennen");
        ((NameDialog)Haupt.Dialog!).Name = andere;
        Taste(Key.Enter);
        Assert.That(Haupt.Dialog, Is.InstanceOf<FrageDialog>(), "Name schon vergeben");
        Taste(Key.Enter);
        Assert.That(((NameDialog)Haupt.Dialog!).Name, Is.EqualTo(andere));
        ((NameDialog)Haupt.Dialog!).Name = "Ganz neu";
        Taste(Key.Enter);

        Assert.That(liste.Eintraege[0].Name, Is.EqualTo("Ganz neu"));
        Assert.That(Tresor.Vorlagen[0].Felder, Is.EqualTo(alt.Felder));
        Bild("101-vorlagenliste");
        Klick("Schließen");
        Assert.That(Tresor.Schublade!.Angaben, Does.Contain("Ganz neu").And.Not.Contain(alt.Name));
    }
}
