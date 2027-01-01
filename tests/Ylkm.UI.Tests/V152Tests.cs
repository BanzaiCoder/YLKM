using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using Ylkm.Core;
using Ylkm.Core.Modell;
using Ylkm.Core.Speicherung;
using Ylkm.UI.Dienste;
using Ylkm.UI.ViewModels;
using Ylkm.UI.Views;

namespace Ylkm.UI.Tests;

/// <summary>Neu in Version 1.5.2, Windows.</summary>
public class V152Tests : OberflaechenTest
{
    private void Beispiel()
    {
        StartenMitTresor();
        foreach (string name in new[] { "Eins", "Zwei", "Drei", "Vier", "Fünf" })
        {
            Tresor.Auswahl = null;
            Anlegen(name, true);
        }
        foreach (string name in new[] { "A", "B", "C" })
        {
            Tresor.Auswahl = Knoten("Drei");
            Anlegen(name, false);
            Klick("Abbrechen");
        }
        Tresor.Auswahl = Knoten("Eins");
        Warten();
    }

    private static Point Mitte(Control c, Visual relativ, double hoehe = 0.5) => c.TranslatePoint(new Point(Math.Min(60, c.Bounds.Width / 2), c.Bounds.Height * hoehe), relativ)!.Value;
    private ListBox Liste => Fenster.GetVisualDescendants().OfType<ListBox>().Single(l => l.Name == "Inhaltsliste");
    private Point Rechts(string name, double hoehe = 0.5) => Mitte(Liste.GetRealizedContainers().Single(c => ((KnotenViewModel)c.DataContext!).Name == name), Fenster, hoehe);
    private Point Links(KnotenViewModel k, double hoehe = 0.5) => Fenster.GetVisualDescendants().OfType<TreeViewItem>().Single(t => t.DataContext == k)
        .GetVisualDescendants().OfType<Control>().First(c => c.Name == "PART_LayoutRoot") is var z ? z.TranslatePoint(new Point(120, z.Bounds.Height * hoehe), Fenster)!.Value : default;
    private KnotenViewModel Verweis(string name) => Tresor.Baum[0].Kinder.Single(k => k.Name == name);
    private void Rechtsklick(Point ort) { Fenster.MouseDown(ort, MouseButton.Right); Fenster.MouseUp(ort, MouseButton.Right); Warten(); }
    private string Ausweichend() => string.Join(" ", Alle(Tresor.Baum).Where(k => k.Ausweichen != 0).Select(k => k.Name + (k.Ausweichen < 0 ? "↑" : "↓")));
    private static IEnumerable<KnotenViewModel> Alle(IEnumerable<KnotenViewModel> l) => l.SelectMany(k => Alle(k.Kinder).Prepend(k));

    [AvaloniaTest]
    public void Beim_Ziehen_ruecken_die_Nachbarn_auseinander_und_wieder_zusammen()
    {
        Beispiel();
        Ziehen(Links(Knoten("Eins")), Links(Knoten("Vier"), 0.9));
        Assert.That(Ausweichend(), Is.EqualTo("Vier↑ Fünf↓"));
        Verstreichen(200);
        Bild("201-ziehen-luecke");
        Fenster.MouseMove(Links(Knoten("Zwei"), 0.9), RawInputModifiers.LeftMouseButton);
        Warten();
        Assert.That(Ausweichend(), Is.EqualTo("Zwei↑ Drei↓"), "die vorigen sind zurück an ihrem Platz");
        // hinter ein aufgeklapptes Verzeichnis heißt hinter dessen Inhalt
        Fenster.MouseMove(Links(Knoten("Drei"), 0.9), RawInputModifiers.LeftMouseButton);
        Warten();
        Assert.That(Ausweichend(), Is.EqualTo("C↑ Vier↓"));
        Assert.That(Knoten("Vier").ZielDavor, Is.True);
        Loslassen(Links(Knoten("Drei"), 0.9));
        Assert.That(BaumAlsText(), Is.EqualTo("Zwei Drei[A B C] Eins Vier Fünf"));
        Assert.That(Ausweichend(), Is.Empty);
        // Abbruch mit Esc
        Ziehen(Links(Knoten("A")), Links(Knoten("C"), 0.9));
        Assert.That(Ausweichend(), Is.EqualTo("C↑ Eins↓"));
        Taste(Key.Escape);
        Assert.That(Ausweichend(), Is.Empty);
        Loslassen(Links(Knoten("C")));
        Assert.That(BaumAlsText(), Does.Contain("Drei[A B C]"));
    }

    [AvaloniaTest]
    public void Rechts_verschieben_und_Menue()
    {
        Beispiel();
        Tresor.Auswahl = Knoten("Drei");
        Warten();
        Ziehen(Rechts("A"), Rechts("B", 0.8));
        Assert.That(Ausweichend(), Is.EqualTo("B↑ C↓"));
        Verstreichen(200);
        Bild("202-rechts-ziehen");
        Loslassen(Rechts("B", 0.8));
        Assert.That(BaumAlsText(), Does.Contain("Drei[B A C]"));
        Assert.That(Tresor.Auswahl, Is.EqualTo(Knoten("Drei")), "das Verzeichnis bleibt stehen");

        // von rechts in ein Verzeichnis links, mit Strg als Kopie
        Ziehen(Rechts("C"), Links(Knoten("Eins")));
        Assert.That(Knoten("Eins").ZielHinein, Is.True);
        Loslassen(Links(Knoten("Eins")));
        Assert.That(BaumAlsText(), Does.StartWith("Eins[C] Zwei Drei[B A]"));

        Rechtsklick(Rechts("A"));
        var menue = Fenster.GetVisualDescendants().OfType<TreeView>().Single().ContextMenu!;
        Assert.That(menue.IsOpen, Is.True);
        Assert.That((Tresor.Menueziel!.Name, Tresor.HatAuswahl, Tresor.IstSchubladeGewaehlt), Is.EqualTo(("A", true, true)));
        Bild("203-rechts-menue");
        Tresor.UmbenennenCommand.Execute(null);
        menue.Close();
        Warten();
        Assert.That(Tresor.Menueziel, Is.Null);
        ((NameDialog)Haupt.Dialog!).Name = "Alpha";
        Klick("Umbenennen");
        Assert.That(BaumAlsText(), Does.Contain("Drei[B Alpha]"));
        Assert.That(Tresor.Auswahl!.Name, Is.EqualTo("Drei"));

        // Bearbeiten öffnet sie, auf freier Fläche gilt das Menü für das Verzeichnis
        Rechtsklick(Rechts("B"));
        Tresor.BearbeitenCommand.Execute(null);
        menue.Close();
        Warten();
        Assert.That((Tresor.Schublade!.Name, Tresor.Schublade.IstBearbeitung), Is.EqualTo(("B", true)));
        Klick("Abbrechen");
        var titel = Fenster.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Name == "AuswahlName");
        var aufVerzeichnis = titel.TranslatePoint(new Point(10, titel.Bounds.Height / 2), Fenster)!.Value;
        for (int i = 0; i < 2; i++) { Fenster.MouseDown(aufVerzeichnis, MouseButton.Left); Fenster.MouseUp(aufVerzeichnis, MouseButton.Left); }
        Warten();
        Assert.That((Tresor.Auswahl!.Name, Tresor.HatVerzeichnis), Is.EqualTo(("Drei", true)), "Doppelklick auf das Verzeichnis im Titel");
        var frei = Rechts("Alpha", 0.5) + new Point(0, 200);
        Rechtsklick(frei);
        Assert.That(menue.IsOpen, Is.True);
        Assert.That(Tresor.Menueziel, Is.Null);
        menue.Close();
        Warten();

        // Tastenkürzel gelten für die Zeile
        Fenster.MouseDown(Rechts("B"), MouseButton.Left); Fenster.MouseUp(Rechts("B"), MouseButton.Left); Warten();
        Taste(Key.D, RawInputModifiers.Control);
        Assert.That(BaumAlsText(), Does.Contain("Drei[B B_01 Alpha]"));
        Taste(Key.Delete);
        Klick("In den Papierkorb");
        Assert.That(BaumAlsText(), Does.Contain("Drei[B_01 Alpha]"));
        Assert.That(Tresor.Auswahl!.Name, Is.EqualTo("Drei"));
    }

    [AvaloniaTest]
    public void Favoriten_umordnen_umbenennen_und_kopieren()
    {
        Beispiel();
        foreach (string name in new[] { "A", "B", "C" }) _ = Tresor.FavoritSetzenAsync(Knoten(name).Id, true);
        Warten();
        Assert.That(BaumAlsText(), Does.StartWith("Favoriten[A B C] Eins"));
        Ziehen(Links(Verweis("C")), Links(Verweis("A"), 0.2));
        Assert.That(Verweis("A").ZielDavor, Is.True);
        Verstreichen(200);
        Bild("204-favoriten-ziehen");
        Loslassen(Links(Verweis("A"), 0.2));
        Assert.That(BaumAlsText(), Does.StartWith("Favoriten[C A B] Eins"));
        Assert.That(BaumAlsText(), Does.Contain("Drei[A B C]"), "am eigentlichen Ort bleibt die Reihenfolge");
        // Nach außerhalb geht es nicht
        Ziehen(Links(Verweis("C")), Links(Knoten("Zwei")));
        Loslassen(Links(Knoten("Zwei")));
        Assert.That(BaumAlsText(), Does.StartWith("Favoriten[C A B] Eins Zwei Drei[A B C]"));

        Tresor.Auswahl = Verweis("A");
        Tresor.UmbenennenCommand.Execute(null);
        Assert.That(((NameDialog)Haupt.Dialog!).Hinweis, Does.Contain("im Verzeichnis „Drei“"));
        Bild("205-favorit-umbenennen");
        ((NameDialog)Haupt.Dialog!).Name = "Alpha";
        Klick("Umbenennen");
        Assert.That(BaumAlsText(), Does.StartWith("Favoriten[C Alpha B] Eins Zwei Drei[Alpha B C]"));
        Tresor.KopierenCommand.Execute(null);
        Assert.That(((FrageDialog)Haupt.Dialog!).Text, Does.Contain("„Alpha_01“").And.Contain("im Verzeichnis „Drei“"));
        Bild("206-favorit-kopieren");
        Klick("Kopie erstellen");
        Assert.That(BaumAlsText(), Does.StartWith("Favoriten[C Alpha Alpha_01 B] Eins Zwei Drei[Alpha Alpha_01 B C]"));
        Assert.That(Tresor.Auswahl!.IstVerweis, Is.True);

        // Die Reihenfolge übersteht das Sperren
        Haupt.SofortSperren();
        using var sitzung = TresorSitzung.Oeffnen(new DateiSpeicher(Pfad), Passwort);
        Assert.That(string.Join(" ", sitzung.Verwaltung.Favoriten.Select(s => s.Name)), Is.EqualTo("C Alpha Alpha_01 B"));
    }

    [AvaloniaTest]
    public void Felder_ruecken_beim_Ziehen_auseinander_und_Abbrechen_bietet_Speichern_an()
    {
        StartenMitTresor();
        Fenster.Height = 1100;
        Anlegen("Bank", false, "Bankverbindung");
        var liste = Fenster.GetVisualDescendants().OfType<Feldliste>().Single(l => l.IsEffectivelyVisible);
        Point Griff(int i) => liste.ContainerFromIndex(i)!.TranslatePoint(new Point(10, 30), Fenster)!.Value;
        Ziehen(Griff(0), Griff(2) + new Point(0, liste.ContainerFromIndex(2)!.Bounds.Height * 0.6));
        var e = Tresor.Schublade!.Entwuerfe;
        Assert.That(e.Select(x => x.Ausweichen), Is.EqualTo(new[] { 0, 0, -1, 1, 0, 0, 0, 0 }));
        Verstreichen(200);
        Bild("207-felder-luecke");
        Loslassen(Griff(2) + new Point(0, 100));
        Assert.That(e.Select(x => x.Ausweichen), Is.All.Zero);
        Assert.That(e[2].Bezeichnung, Is.EqualTo("Bank"));

        Klick("Abbrechen");
        var dialog = (UngespeichertDialog)Haupt.Dialog!;
        Bild("208-abbrechen");
        Klick("Weiter bearbeiten");
        Assert.That(Tresor.Schublade.IstBearbeitung, Is.True);
        Klick("Abbrechen");
        Klick("Speichern");
        Assert.That((Tresor.Schublade.IstBearbeitung, Tresor.Schublade.Felder[2].Bezeichnung), Is.EqualTo((false, "Bank")));
    }

    [AvaloniaTest]
    public void Sperren_raeumt_alles_aus_dem_Speicher()
    {
        StartenMitTresor();
        Anlegen("Login", false, "Account-Login");
        var verweise = Bearbeiten();
        Haupt.SofortSperren();
        Warten();
        Taste(Key.Tab);
        Verstreichen(300);
        for (int i = 0; i < 6; i++) { Warten(); GC.Collect(); GC.WaitForPendingFinalizers(); }
        Assert.That(verweise.Select(v => v.TryGetTarget(out _)), Is.All.False, "Tresor, Tresorschublade und Entwurf");

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        List<WeakReference<object>> Bearbeiten()
        {
            var s = Tresor.Schublade!;
            s.Entwuerfe[3].Wert = "geheim-4711";
            Fenster.GetVisualDescendants().OfType<TextBox>().First(t => t.DataContext == s.Entwuerfe[3]).Focus();
            Warten();
            return [new(Tresor), new(s), new(s.Entwuerfe[3])];
        }
    }

    [AvaloniaTest]
    public void Offene_Dialoge_werden_beim_Sperren_geleert()
    {
        StartenMitTresor();
        Haupt.GeneratorCommand.Execute(null);
        var generator = (GeneratorDialog)Haupt.Dialog!;
        Assert.That(generator.Vorschau, Is.Not.Empty);
        Haupt.SofortSperren();
        Warten();
        Assert.That(generator.Vorschau, Is.Empty);
        Assert.That(Haupt.HatDialog, Is.False);
    }

    [AvaloniaTest]
    public void KeePass_Datei_importieren()
    {
        StartenMitTresor();
        string ort = Path.Combine(Ordner, "alt.kdbx");
        File.Copy(Path.Combine(AppContext.BaseDirectory, "Daten", "argon2d.kdbx"), ort);
        Dateien.Austauschpfad = ort;
        Haupt.ImportierenCommand.Execute(null);
        WartenBis(() => Haupt.Dialog is KdbxDialog);
        var dialog = (KdbxDialog)Haupt.Dialog!;
        Tippen("falsch");
        Bild("w210-kdbx");
        Klick("Weiter");
        WartenBis(() => dialog.Fehler is not null);
        Assert.That(dialog.Fehler, Does.Contain("passt nicht"));
        dialog.Passwort = "Prüf-Passwort 1";
        dialog.OeffnenCommand.Execute(null);
        WartenBis(() => Haupt.Dialog is ImportDialog);
        Assert.That(((ImportDialog)Haupt.Dialog!).Hinweis, Does.Contain("Anhänge").IgnoreCase);
        Bild("w211-kdbx-import");
        Klick("Importieren");
        WartenBis(() => Haupt.Dialog is FrageDialog);
        Klick("OK");
        Assert.That(BaumAlsText(), Is.EqualTo("Import alt[Banken[Depot[Depot X] Giro] Mail]"));
    }

    [AvaloniaTest]
    public void Sperre_waehrend_des_Oeffnens()
    {
        TresorSitzung.Erstellen(new DateiSpeicher(Pfad), Passwort).Dispose();
        Starten(Pfad);
        Tippen(Passwort);
        _ = ((StartViewModel)Haupt.Inhalt).OeffnenCommand.ExecuteAsync(null);
        Assert.That(Haupt.Arbeitet, Is.True);
        Haupt.SofortSperren(); // Win+L
        WartenBis(() => !Haupt.Arbeitet);
        Verstreichen(100);
        Assert.That(Haupt.Inhalt, Is.InstanceOf<StartViewModel>(), "der Tresor öffnet sich nicht hinter dem Sperrbildschirm");
        Assert.That((Haupt.SperreAusstehend, ((StartViewModel)Haupt.Inhalt).Passwort), Is.EqualTo((false, "")));
        Tippen(Passwort);
        Taste(Key.Enter);
        WartenBis(() => Haupt.Inhalt is TresorViewModel);
    }

    [AvaloniaTest]
    public void Sperre_verwirft_einen_Import_ohne_Tresor()
    {
        Starten();
        string ort = Path.Combine(Ordner, "alt.txt");
        File.WriteAllText(ort, "Mail\nPasswort: geheim");
        Dateien.Austauschpfad = ort;
        Haupt.ImportierenCommand.Execute(null);
        WartenBis(() => Haupt.Dialog is ImportDialog);
        Haupt.SofortSperren();
        Warten();
        Assert.That(Haupt.Dialog, Is.Null);

        // schon beim Anlegen des neuen Tresors
        Haupt.ImportierenCommand.Execute(null);
        WartenBis(() => Haupt.Dialog is ImportDialog);
        Dateien.Pfad = Pfad;
        Klick("Importieren");
        WartenBis(() => Haupt.Inhalt is StartViewModel { IstNeu: true });
        Haupt.SofortSperren();
        Warten();
        Assert.That(((StartViewModel)Haupt.Inhalt).IstNeu, Is.False);
    }

    [AvaloniaTest]
    public async Task Misslungenes_Kopieren_laesst_das_Loeschen_geplant()
    {
        var ablage = new Blockierbar();
        var dienst = new Kopierdienst(ablage, TimeSpan.FromMilliseconds(300));
        Assert.That(await dienst.KopierenAsync("geheim", true), Is.True);
        ablage.Blockiert = true;
        Assert.That(await dienst.KopierenAsync("anderes", true), Is.False);
        ablage.Blockiert = false;
        Verstreichen(500);
        Assert.That(ablage.Inhalt, Is.Null);
    }

    private sealed class Blockierbar : IZwischenablage
    {
        public bool Blockiert { get; set; }
        public string? Inhalt { get; private set; }
        private Task Tun(Action aktion) { if (Blockiert) throw new InvalidOperationException(); aktion(); return Task.CompletedTask; }
        public Task SetzenAsync(string text, TimeSpan? loeschenNach) => Tun(() => Inhalt = text);
        public Task<bool> IstUnveraendertAsync() => Task.FromResult(true);
        public Task LeerenAsync() => Tun(() => Inhalt = null);
    }
}
