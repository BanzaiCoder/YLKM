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

public class FavoritenTests : OberflaechenTest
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
    private void Lade(string name, string? ort = null) { Waehlen(ort); Anlegen(name, false); Klick("Abbrechen"); }
    private void Waehlen(string? name) { Tresor.Auswahl = name is null ? null : Tresor.Baum.Select(k => Suchen(k, name)).First(k => k is not null); Warten(); }
    private static KnotenViewModel? Suchen(KnotenViewModel k, string name) =>
        k.IstVirtuell ? null : k.Name == name ? k : k.Kinder.Select(x => Suchen(x, name)).FirstOrDefault(x => x is not null);
    private KnotenViewModel Verweis(string name) => Tresor.Baum[0].Kinder.Single(k => k.Name == name);

    private Point VerweisZeile(string name) => ZeileZu(Verweis(name));
    private Point ZeileZu(KnotenViewModel knoten)
    {
        var zeile = Fenster.GetVisualDescendants().OfType<TreeViewItem>().Single(t => t.DataContext == knoten)
            .GetVisualDescendants().OfType<Control>().First(c => c.Name == "PART_LayoutRoot");
        return zeile.TranslatePoint(new Point(120, zeile.Bounds.Height / 2), Fenster)!.Value;
    }

    private double TextLinks(string name)
    {
        var text = Fenster.GetVisualDescendants().OfType<TreeView>().Single().GetVisualDescendants().OfType<TextBlock>().First(t => t.Text == name);
        return text.TranslatePoint(default, Fenster)!.Value.X;
    }

    private void Beispiel()
    {
        StartenMitTresor();
        Fenster.Height = 900;
        Warten();
        Verzeichnis("Finanzen"); Verzeichnis("Bank A", "Finanzen"); Verzeichnis("Bank B", "Finanzen");
        Lade("Giro", "Bank A"); Lade("Depot", "Bank B"); Lade("Schufa", "Finanzen");
        Verzeichnis("Shopping"); Lade("Laden", "Shopping");
        Lade("SEDO");
    }

    private CheckBox Haekchen => Fenster.GetVisualDescendants().OfType<CheckBox>().Single(c => c.Content as string == "Favorit" && c.IsEffectivelyVisible);
    private void HaekchenKlicken() => Klicken(Haekchen.TranslatePoint(new Point(10, Haekchen.Bounds.Height / 2), Fenster)!.Value);

    [AvaloniaTest]
    public void Favoriten_erscheinen_oben_und_bleiben_an_ihrem_Ort()
    {
        Beispiel();
        const string ohne = "Finanzen[Bank A[Giro] Bank B[Depot] Schufa] Shopping[Laden] SEDO";
        Waehlen("Giro");
        Assert.That(Haekchen.IsChecked, Is.False);
        HaekchenKlicken();
        Assert.That(BaumAlsText(), Is.EqualTo("Favoriten[Giro] " + ohne));
        Assert.That((Tresor.Auswahl!.IstVerweis, Haekchen.IsChecked), Is.EqualTo((false, (bool?)true)));

        Klicken(ZeileZu(Knoten("SEDO")), taste: MouseButton.Right);
        var menue = Fenster.GetVisualDescendants().OfType<TreeView>().Single().ContextMenu!;
        var texte = menue.Items.OfType<MenuItem>().Where(m => m.IsVisible).Select(m => m.Header as string).ToList();
        int stelle = texte.IndexOf("Als Favorit markieren");
        Assert.That(menue.Items.OfType<MenuItem>().Where(m => m.IsVisible).ElementAt(stelle - 1).Command, Is.SameAs(Tresor.UmbenennenCommand));
        Assert.That(menue.Items.OfType<MenuItem>().Where(m => m.IsVisible).ElementAt(stelle + 1).Command, Is.SameAs(Tresor.KopierenCommand));
        Bild("110-menue");
        Tresor.FavoritUmschaltenCommand.Execute(null);
        menue.Close();
        Warten();
        Assert.That(BaumAlsText(), Is.EqualTo("Favoriten[Giro SEDO] " + ohne));
        Bild("111-favoriten-dunkel");
        Application.Current!.RequestedThemeVariant = ThemeVariant.Light;
        Bild("112-favoriten-hell");

        // Im Rechtsklickmenü eines Favoriten nur Bearbeiten und Entfernen
        Klicken(VerweisZeile("Giro"), taste: MouseButton.Right);
        Assert.That(menue.Items.OfType<MenuItem>().Where(m => m.IsVisible).Select(m => m.Header as string),
            Is.EqualTo(new[] { "Bearbeiten", "Aus Favoriten entfernen" }));
        Bild("113-favoriten-menue");
        menue.Close();
        Klicken(ZeileZu(Tresor.Baum[0]), taste: MouseButton.Right);
        Assert.That(menue.IsOpen, Is.False);

        // Bearbeiten wirkt an beiden Stellen
        Klicken(VerweisZeile("Giro"));
        Assert.That(Tresor.Auswahl!.IstVerweis, Is.True);
        Assert.That(Tresor.Schublade!.Verzeichnisname, Is.EqualTo("Bank A"));
        Klick("Bearbeiten");
        Tresor.Schublade!.NameEntwurf = "Giro neu";
        Klick("Speichern");
        Assert.That(BaumAlsText(), Is.EqualTo("Favoriten[Giro neu SEDO] " + ohne.Replace("Giro", "Giro neu")));
        Assert.That(Tresor.Auswahl!.IstVerweis, Is.True, "bleibt in den Favoriten gewählt");

        // Entfernen: die Schublade bleibt offen, jetzt an ihrem eigentlichen Ort
        HaekchenKlicken();
        Assert.That(BaumAlsText(), Does.StartWith("Favoriten[SEDO] "));
        Assert.That((Tresor.Auswahl!.Name, Tresor.Auswahl.IstVerweis), Is.EqualTo(("Giro neu", false)));
        Klicken(VerweisZeile("SEDO"));
        Tresor.FavoritUmschaltenCommand.Execute(null);
        Warten();
        Assert.That(BaumAlsText(), Does.StartWith("Finanzen"));
        Assert.That(Tresor.Auswahl!.Name, Is.EqualTo("SEDO"));
    }

    [AvaloniaTest]
    public void Favoriten_lassen_sich_nicht_versehentlich_veraendern()
    {
        Beispiel();
        Waehlen("Giro");
        HaekchenKlicken();
        string vorher = BaumAlsText();
        Klicken(VerweisZeile("Giro"));
        foreach (var taste in new[] { Key.F2, Key.Delete })
        {
            Taste(taste);
            Assert.That(Haupt.Dialog, Is.Null, taste.ToString());
        }
        Taste(Key.D, RawInputModifiers.Control);
        Klicken(VerweisZeile("Giro"), RawInputModifiers.Control);
        Klicken(ZeileZu(Tresor.Baum[0]), RawInputModifiers.Shift);
        Ziehen(VerweisZeile("Giro"), ZeileZu(Knoten("Shopping")));
        Loslassen(ZeileZu(Knoten("Shopping")));
        Ziehen(ZeileZu(Knoten("SEDO")), ZeileZu(Tresor.Baum[0]));
        Loslassen(ZeileZu(Tresor.Baum[0]));
        Assert.That(BaumAlsText(), Is.EqualTo(vorher));
        Assert.That(Tresor.HatMarkierung, Is.False);

        // Neues entsteht neben der echten Schublade, bei den Favoriten selbst auf der obersten Ebene
        Tresor.Auswahl = Verweis("Giro");
        Anlegen("Neben Giro", false);
        Klick("Abbrechen");
        Tresor.Auswahl = Tresor.Baum[0];
        Anlegen("Oben", false);
        Klick("Abbrechen");
        Assert.That(BaumAlsText(), Is.EqualTo("Favoriten[Giro] Finanzen[Bank A[Giro Neben Giro] Bank B[Depot] Schufa] Shopping[Laden] SEDO Oben"));

        // Im Papierkorb zählt es nicht, danach wieder
        Waehlen("Giro");
        Fenster.GetVisualDescendants().OfType<Ylkm.UI.Views.TresorView>().Single().BaumFokussieren();
        Taste(Key.Delete);
        Klick("In den Papierkorb");
        Assert.That(BaumAlsText(), Does.StartWith("Finanzen"));
        _ = Tresor.WiederherstellenAsync(Tresor.Papierkorb[0].Id);
        Warten();
        Assert.That(BaumAlsText(), Does.StartWith("Favoriten[Giro]"));
    }

    [AvaloniaTest]
    public void Angefangene_Bearbeitung_eines_Favoriten_wird_beim_Sperren_gesichert()
    {
        Beispiel();
        Waehlen("Giro");
        HaekchenKlicken();
        Tresor.Auswahl = Verweis("Giro");
        Warten();
        Klick("Bearbeiten");
        Tresor.Schublade!.NotizenEntwurf = "offen";
        Assert.That(Tresor.OhneRueckfrageSichern(), Is.Not.Null);
        Tresor.SitzungBeenden();

        using var sitzung = TresorSitzung.Oeffnen(new DateiSpeicher(Pfad), Passwort);
        var bank = sitzung.Verwaltung.Dokument.Wurzel.Unterverzeichnisse[0].Unterverzeichnisse[0];
        Assert.That(bank.Schubladen.Select(s => (s.Name, s.IstFavorit)),
            Is.EqualTo(new[] { ("Giro", true), ("Giro (nicht gespeicherter Entwurf)", false) }));
    }

    [AvaloniaTest]
    public void Alles_auf_und_zuklappen()
    {
        Beispiel();
        Waehlen("Giro");
        HaekchenKlicken();
        Klicken(ZeileZu(Knoten("SEDO")));
        Taste(Key.Up, RawInputModifiers.Control);
        Assert.That(Fenster.GetVisualDescendants().OfType<TreeViewItem>().Count(t => t.IsEffectivelyVisible), Is.EqualTo(4));
        Bild("114-zugeklappt");
        Taste(Key.Down, RawInputModifiers.Control);
        Assert.That(Fenster.GetVisualDescendants().OfType<TreeViewItem>().Count(t => t.IsEffectivelyVisible), Is.EqualTo(11));

        // Mit einer verborgenen Auswahl wirken die Tasten weiter
        Klicken(ZeileZu(Knoten("Depot")));
        foreach (string knopf in new[] { "ZuklappKnopf", "AufklappKnopf" })
        {
            var b = Fenster.GetVisualDescendants().OfType<Button>().Single(x => x.Name == knopf);
            Klicken(b.TranslatePoint(new Point(b.Bounds.Width / 2, b.Bounds.Height / 2), Fenster)!.Value);
            Assert.That(Knoten("Finanzen").IstAufgeklappt, Is.EqualTo(knopf == "AufklappKnopf"));
            Assert.That(Tresor.Schublade?.Name, Is.EqualTo("Depot"));
        }
        Taste(Key.Up, RawInputModifiers.Control);
        Taste(Key.Down, RawInputModifiers.Control);
        Assert.That(Knoten("Bank B").IstAufgeklappt, Is.True);
    }

    [AvaloniaTest]
    public void Schubladen_neben_Unterverzeichnissen_stehen_unter_ihrem_Verzeichnis()
    {
        Beispiel();
        Assert.That(TextLinks("Schufa"), Is.EqualTo(TextLinks("Finanzen")).Within(0.5));
        Assert.That(TextLinks("Giro"), Is.GreaterThan(TextLinks("Bank A")));
        Assert.That(TextLinks("Laden"), Is.GreaterThan(TextLinks("Shopping")), "ohne Unterverzeichnisse wie bisher eingerückt");
        double Hoehe(string name) => Fenster.GetVisualDescendants().OfType<Border>()
            .Single(b => b.Classes.Contains("trennlinie") && ((KnotenViewModel)b.DataContext!).Name == name).Bounds.Height;
        Assert.That((Hoehe("Shopping"), Hoehe("SEDO"), Hoehe("Schufa")), Is.EqualTo((2.0, 2.0, 1.0)));
    }

    [AvaloniaTest]
    public void Karteireiter_beginnen_immer_am_Textanfang()
    {
        Starten();
        Haupt.InfoCommand.Execute(null);
        Warten();
        Bild("115-ueber");
        var info = (InfoDialog)Haupt.Dialog!;
        ScrollViewer Bildlauf() => Fenster.GetVisualDescendants().OfType<ListBox>().Single(l => l.Name == "Lizenztext").FindDescendantOfType<ScrollViewer>()!;
        foreach (int reiter in new[] { 1, 2, 1, 2 })
        {
            info.Reiter = reiter;
            Warten();
            Assert.That(Bildlauf().Offset.Y, Is.Zero, $"Reiter {reiter}");
            Bildlauf().Offset = new Vector(0, 3000);
            Warten();
            Assert.That(Bildlauf().Offset.Y, Is.GreaterThan(1000));
        }
    }
}
