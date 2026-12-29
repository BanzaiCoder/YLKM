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
using Ylkm.UI.Dienste;
using Ylkm.UI.ViewModels;
using Ylkm.UI.Views;

namespace Ylkm.UI.Tests;

public class BedienungTests : OberflaechenTest
{
    [SetUp]
    public void Hell() => Application.Current!.RequestedThemeVariant = ThemeVariant.Light;

    private T Finden<T>(string name) where T : Control => Fenster.GetVisualDescendants().OfType<T>().Single(c => c.Name == name);

    private void Maus(Point ort, RawInputModifiers zusatz = RawInputModifiers.None, MouseButton taste = MouseButton.Left)
    {
        Fenster.MouseDown(ort, taste, zusatz);
        Fenster.MouseUp(ort, taste, zusatz);
        Warten();
    }

    private void Schubladen(params string[] namen)
    {
        foreach (string name in namen)
        {
            Anlegen(name, false);
            Klick("Abbrechen");
        }
    }

    private string Markiert => string.Join(" ", Tresor.Markiert.Select(k => k.Name));

    [AvaloniaTest]
    public void Mehrere_markieren_und_loeschen()
    {
        StartenMitTresor();
        Schubladen("A", "B", "C", "D");
        Tresor.Auswahl = null;
        Anlegen("Ordner", true);
        Tresor.Auswahl = null;
        Warten();

        Maus(Zeile("A"));
        Maus(Zeile("C"), RawInputModifiers.Control);
        Assert.That(Markiert, Is.EqualTo("A C"));
        Assert.That(Tresor.Auswahl, Is.Null);
        Bild("80-markiert");
        Maus(Zeile("Ordner"), RawInputModifiers.Control);
        Assert.That(Markiert, Is.EqualTo("Ordner A C"));
        Bild("80b-markiert-gemischt");
        Taste(Key.Delete);
        Assert.That(Haupt.Dialog, Is.InstanceOf<FrageDialog>(), "Verzeichnisse nur einzeln löschen");
        Taste(Key.Enter);
        Assert.That(BaumAlsText(), Is.EqualTo("Ordner A B C D"));
        Maus(Zeile("Ordner"), RawInputModifiers.Control);
        Assert.That(Markiert, Is.EqualTo("A C"));
        Maus(Zeile("C"), RawInputModifiers.Control);
        Assert.That((Markiert, Tresor.Auswahl!.Name), Is.EqualTo(("", "A")));
        Maus(Zeile("C"), RawInputModifiers.Shift);
        Assert.That(Markiert, Is.EqualTo("A B C"));

        Taste(Key.A, RawInputModifiers.Control);
        Taste(Key.X, RawInputModifiers.Control);
        Assert.That(Markiert, Is.EqualTo("A B C"));
        Assert.That(Tresor.Papierkorb, Is.Empty);

        Maus(Zeile("B"), taste: MouseButton.Right);
        Assert.That(Markiert, Is.EqualTo("A B C"), "Rechtsklick auf Markiertes gilt für alle");
        Bild("81-markiert-menue");
        Taste(Key.Escape);
        Assert.That(Markiert, Is.EqualTo("A B C"));

        Taste(Key.Delete);
        Assert.That(((MehrereLoeschenDialog)Haupt.Dialog!).Zeilen.Select(z => z.Name), Is.EqualTo(new[] { "A", "B", "C" }));
        Bild("82-mehrere-loeschen");
        Taste(Key.Enter); // Vorgabe ist Abbrechen
        Assert.That(Haupt.Dialog, Is.Null);
        Assert.That(BaumAlsText(), Is.EqualTo("Ordner A B C D"));
        Taste(Key.Delete);
        Klick("In den Papierkorb");
        Assert.That(BaumAlsText(), Is.EqualTo("Ordner D"));
        Assert.That(Tresor.Papierkorb, Has.Count.EqualTo(3));
        Assert.That(Tresor.HatMarkierung, Is.False);
    }

    [AvaloniaTest]
    public void Klick_und_Esc_heben_die_Markierung_auf()
    {
        StartenMitTresor();
        Schubladen("A", "B", "C");
        Maus(Zeile("A"));
        Maus(Zeile("B"), RawInputModifiers.Control);
        Taste(Key.Escape);
        Assert.That(Tresor.HatMarkierung, Is.False);
        Maus(Zeile("A"));
        Maus(Zeile("B"), RawInputModifiers.Control);
        Maus(Zeile("C"));
        Assert.That((Markiert, Tresor.Auswahl!.Name), Is.EqualTo(("", "C")));
        Maus(Zeile("A"), RawInputModifiers.Shift);
        Taste(Key.F, RawInputModifiers.Control);
        Tippen("B");
        Assert.That(Tresor.HatMarkierung, Is.False);
    }

    [AvaloniaTest]
    public void Ab_zehn_muss_die_Anzahl_eingetippt_werden()
    {
        StartenMitTresor();
        Schubladen([.. Enumerable.Range(1, 10).Select(i => $"S{i:00}")]);
        Maus(Zeile("S01"));
        Maus(Zeile("S10"), RawInputModifiers.Shift);
        Klick("In den Papierkorb …");
        Bild("83-zehn-loeschen");
        Assert.That(((MehrereLoeschenDialog)Haupt.Dialog!).LoeschenCommand.CanExecute(null), Is.False);
        Tippen("10");
        Klick("In den Papierkorb");
        Assert.That(Tresor.Papierkorb, Has.Count.EqualTo(10));
    }

    private Point Name(string name)
    {
        var text = Fenster.GetVisualDescendants().OfType<TreeView>().Single().GetVisualDescendants().OfType<TextBlock>().Single(t => t.Text == name);
        return text.TranslatePoint(new Point(3, text.Bounds.Height / 2), Fenster)!.Value;
    }

    [AvaloniaTest]
    public void Zweiter_langsamer_Klick_benennt_um()
    {
        Zeiten = new Zeiten { UmbenennenNach = TimeSpan.FromMilliseconds(100) };
        StartenMitTresor();
        Schubladen("Alpha", "Beta");
        Maus(Name("Alpha"));
        Verstreichen(700);
        Assert.That(Haupt.Dialog, Is.Null, "Der erste Klick wählt nur aus");
        Maus(Name("Alpha"));
        Assert.That(Haupt.Dialog, Is.Null);
        Verstreichen(300);
        Warten();
        Assert.That(((NameDialog)Haupt.Dialog!).Name, Is.EqualTo("Alpha"));
        Taste(Key.Escape);

        Verstreichen(700);
        Maus(Name("Beta"));
        Maus(Name("Beta")); // Doppelklick, auch auf eine noch nicht gewählte Zeile
        Verstreichen(50);
        Warten();
        Assert.That(((NameDialog)Haupt.Dialog!).Name, Is.EqualTo("Beta"));
        Tippen("n");
        Assert.That(((NameDialog)Haupt.Dialog!).Name, Is.EqualTo("Betan"), "Nichts ist markiert, der Cursor steht am Ende");
        Bild("97-umbenennen");
        Taste(Key.Escape);
        Tresor.Auswahl = null;
        Anlegen("Ordner", true);
        Maus(Name("Beta"));
        Verstreichen(700);
        Maus(Name("Ordner"));
        Verstreichen(700);
        Maus(Name("Ordner"));
        Maus(Name("Ordner"));
        Verstreichen(500);
        Assert.That(Haupt.Dialog, Is.Null, "Doppelklick klappt Verzeichnisse auf und zu");
    }

    [AvaloniaTest]
    public void Suche_laesst_sich_sichtbar_und_mit_Esc_beenden()
    {
        StartenMitTresor();
        Schubladen("Alpha", "Beta");
        Assert.That(Finden<Button>("SucheBeenden").IsEffectivelyVisible, Is.False);
        double vorher = Finden<TextBox>("Suchfeld").TranslatePoint(default, Fenster)!.Value.X;
        Taste(Key.F, RawInputModifiers.Control);
        Tippen("alpha");
        Assert.That(Finden<TextBox>("Suchfeld").TranslatePoint(default, Fenster)!.Value.X, Is.EqualTo(vorher));
        Bild("84-suche-aktiv");
        Klick("Suche beenden");
        Assert.That(Tresor.HatSuche, Is.False);

        Taste(Key.F, RawInputModifiers.Control);
        Tippen("alpha");
        Taste(Key.Down);
        Fenster.GetVisualDescendants().OfType<SchubladeView>().Single(v => v.IsEffectivelyVisible).Focus();
        Taste(Key.Escape); // Fokus rechts, nicht im Suchfeld
        Assert.That(Tresor.HatSuche, Is.False);
        Assert.That(Tresor.Auswahl!.Name, Is.EqualTo("Alpha"));
    }

    [AvaloniaTest]
    public void Bildschirmschutz_ist_nach_jedem_Start_aktiv()
    {
        StartenMitTresor();
        var gemeldet = new List<bool>();
        var haupt = new HauptViewModel(Dateien, Zwischenablage, null!, Haupt.Einstellungen) { BildschirmschutzSetzen = gemeldet.Add };
        haupt.AufnahmenUmschaltenCommand.Execute(null);
        Assert.That((haupt.AufnahmenErlaubt, gemeldet[0]), Is.EqualTo((true, false)));
        haupt.AufnahmenUmschaltenCommand.Execute(null);
        Assert.That((haupt.AufnahmenErlaubt, gemeldet[1]), Is.EqualTo((false, true)));
        haupt.AufnahmenUmschaltenCommand.Execute(null);
        haupt.Einstellungen.Speichern();
        Assert.That(File.ReadAllText(haupt.Einstellungen.Pfad), Does.Not.Contain("ufnahme"));
        Assert.That(NeuesHaupt().AufnahmenErlaubt, Is.False);

        Haupt.AufnahmenUmschaltenCommand.Execute(null);
        Warten();
        Assert.That(Finden<TextBlock>("Aufnahmehinweis").IsEffectivelyVisible, Is.True);
        Taste(Key.E, RawInputModifiers.Alt);
        Bild("85-aufnahmen");
    }

    private sealed class Protokoll : Plattform
    {
        public List<(string Art, bool Verhindern)> Aufrufe { get; } = [];
        public override void AufnahmenVerhindern(TopLevel fenster, bool verhindern) => Aufrufe.Add((fenster.GetType().Name, verhindern));
    }

    [AvaloniaTest]
    public void Bildschirmschutz_gilt_ab_dem_Start_und_ist_umschaltbar()
    {
        StartenMitTresor();
        var plattform = new Protokoll();
        var schutz = new Bildschirmschutz(plattform, Fenster);
        Assert.That(plattform.Aufrufe, Is.EqualTo(new[] { ("Hauptfenster", true) }));
        schutz.Setzen(false);
        Assert.That(plattform.Aufrufe[^1], Is.EqualTo(("Hauptfenster", false)));
    }

    [AvaloniaTest]
    public void Vorlagenfenster_mit_Menue_je_Vorlage_laesst_sich_verschieben()
    {
        StartenMitTresor();
        Haupt.VorlagenCommand.Execute(null);
        Warten();
        Bild("86-vorlagen-hell");
        var knopf = Fenster.GetVisualDescendants().OfType<DropDownButton>().First();
        Maus(knopf.TranslatePoint(new Point(20, 10), Fenster)!.Value);
        Assert.That(knopf.Flyout!.IsOpen, Is.True);
        Bild("87-vorlagen-aktionen");
        Taste(Key.Escape);
        Assert.That(Haupt.Dialog, Is.InstanceOf<VorlagenDialog>());

        var zeile = Fenster.GetVisualDescendants().OfType<Border>().First(b => b.Classes.Contains("vorlagenzeile"));
        Maus(zeile.TranslatePoint(new Point(40, 10), Fenster)!.Value, taste: MouseButton.Right);
        Assert.That(zeile.ContextMenu!.IsOpen, Is.True);
        Bild("88-vorlagen-rechtsklick");
        var kopieren = zeile.ContextMenu.Items.OfType<MenuItem>().Single(m => (string)m.Header! == "Kopieren");
        kopieren.Command!.Execute(kopieren.CommandParameter);
        zeile.ContextMenu.Close();
        Warten();
        Assert.That(Tresor.Vorlagen, Has.Count.EqualTo(4));

        var fenster = Finden<Border>("Dialogfenster");
        Point Ort() => fenster.TranslatePoint(default, Fenster)!.Value;
        var leiste = Finden<Border>("Titelleiste").TranslatePoint(new Point(120, 15), Fenster)!.Value;
        var vorher = Ort();
        Ziehen(leiste, leiste + new Point(-90, 40));
        Loslassen(leiste + new Point(-90, 40));
        Assert.That(Ort(), Is.EqualTo(vorher + new Point(-90, 40)));
        leiste += new Point(-90, 40);
        Ziehen(leiste, leiste + new Point(-3000, -3000));
        Loslassen(leiste + new Point(-3000, -3000));
        Assert.That((Ort().X, Ort().Y), Is.EqualTo((0.0, 0.0)), "bleibt im Fenster");

        Application.Current!.RequestedThemeVariant = ThemeVariant.Dark;
        Bild("89-vorlagen-dunkel");
        var kreuz = Finden<Button>("Kreuz");
        Maus(kreuz.TranslatePoint(new Point(20, 15), Fenster)!.Value);
        Assert.That(Haupt.Dialog, Is.Null);
    }

    [AvaloniaTest]
    public void Neues_Feld_der_Vorlage_wird_ins_Bild_geblaettert()
    {
        StartenMitTresor();
        Haupt.VorlagenCommand.Execute(null);
        Warten();
        var liste = (VorlagenDialog)Haupt.Dialog!;
        liste.BearbeitenCommand.Execute(liste.Eintraege.First(v => v.Name == "Bankverbindung"));
        Warten();
        var dialog = (VorlageBearbeitenDialog)Haupt.Dialog!;
        Klick("+ Feld hinzufügen");
        Klick("+ Feld hinzufügen");
        Tippen("Filiale");
        Assert.That(dialog.Felder[^1].Bezeichnung, Is.EqualTo("Filiale"), "Der Cursor steht im neuen Feld");
        var bereich = Finden<ScrollViewer>("Feldbereich");
        var feld = Fenster.GetVisualDescendants().OfType<TextBox>().First(t => t.DataContext == dialog.Felder[^1]);
        double unten = feld.TranslatePoint(new Point(0, feld.Bounds.Height), bereich)!.Value.Y;
        Assert.That(unten, Is.InRange(feld.Bounds.Height, bereich.Bounds.Height));
        Bild("90-neues-feld");

        var kreuz = Finden<Button>("Kreuz");
        Maus(kreuz.TranslatePoint(new Point(20, 15), Fenster)!.Value);
        Assert.That(Haupt.Dialog, Is.InstanceOf<FrageDialog>(), "Auch das × verwirft nichts ohne Rückfrage");
    }

    [AvaloniaTest]
    public void Vorlage_hin_und_zurueck_und_Iban_Schreibweise()
    {
        StartenMitTresor();
        Anlegen("Giro", false, "Bankverbindung");
        var s = Tresor.Schublade!;
        s.Entwuerfe.Single(e => e.Bezeichnung == "Bank").Wert = "Sparkasse";
        s.Entwuerfe.Single(e => e.Bezeichnung == "IBAN").Wert = "de07123412341234123412";
        s.NotizenEntwurf = "Berater Schmidt";
        Klick("Speichern");
        Assert.That(s.Felder.Single(f => f.Bezeichnung == "IBAN").Anzeige, Is.EqualTo("DE07 1234 1234 1234 1234 12"));

        void Wechseln(string vorlage, string bild)
        {
            s.VorlageWechselnCommand.Execute(null);
            Warten();
            ((VorlageWechselnDialog)Haupt.Dialog!).Auswahl = Tresor.Vorlagen.Single(v => v.Name == vorlage);
            Warten();
            Bild(bild);
            Klick("Übernehmen");
            Klick("Speichern");
        }
        Wechseln("Account-Login", "91-wechsel-hin");
        Assert.That(s.Notizen, Is.EqualTo("Berater Schmidt\nBank: Sparkasse\nIBAN: DE07 1234 1234 1234 1234 12"));
        Wechseln("Bankverbindung", "92-wechsel-zurueck");
        Assert.That(s.Notizen, Is.EqualTo("Berater Schmidt"));
        Assert.That(s.Felder.Where(f => f.HatWert).Select(f => f.Anzeige), Is.EqualTo(new[] { "Sparkasse", "DE07 1234 1234 1234 1234 12" }));
    }

    [AvaloniaTest]
    public void Generator_im_Menue_Tools()
    {
        StartenMitTresor();
        Haupt.GeneratorCommand.Execute(null);
        Warten();
        var g = (GeneratorDialog)Haupt.Dialog!;
        Assert.That((g.Vorschau.Length, g.Profil!.Name), Is.EqualTo((20, "Standard")));
        Bild("93-generator-einfach");
        g.Fortgeschritten = true;
        Bild("94-generator-fortgeschritten");
        g.Umlaute = true;
        Assert.That(g.Profil, Is.Null);
        g.Fortgeschritten = false;
        Assert.That(g.Umlaute, Is.False);
        g.Profil = Generatorprofil.Alle.Single(p => p.Name == "Hexadezimal");
        Assert.That(g.Vorschau, Does.Match("^[0-9a-f]{64}$"));
        g.Grossbuchstaben = true;
        Assert.That(g.Vorschau, Does.Match("^[A-Z]{64}$"));

        g.Reiter = 1;
        Assert.That(g.Vorschau.Split('-'), Has.Length.EqualTo(6));
        Application.Current!.RequestedThemeVariant = ThemeVariant.Dark;
        Bild("95-generator-passphrase");
        g.IstVerdeckt = true;
        Assert.That(g.Anzeige, Is.EqualTo(FeldViewModel.Verdeckt));
        Klick("Kopieren");
        Assert.That(Zwischenablage.Inhalt, Is.EqualTo(g.Vorschau));
        Taste(Key.Escape);
        Assert.That(Haupt.Dialog, Is.Null);
    }

    [AvaloniaTest]
    public void Generator_passt_auch_in_das_kleinste_Fenster()
    {
        StartenMitTresor();
        (Fenster.Width, Fenster.Height) = (Fenster.MinWidth, Fenster.MinHeight);
        Haupt.GeneratorCommand.Execute(null);
        Warten();
        ((GeneratorDialog)Haupt.Dialog!).Fortgeschritten = true;
        Warten();
        var knopf = Knopf("Schließen");
        Assert.That(knopf.TranslatePoint(new Point(0, knopf.Bounds.Height), Fenster)!.Value.Y, Is.LessThan(Fenster.ClientSize.Height));
        Assert.That(Finden<Border>("Dialogfenster").TranslatePoint(default, Fenster)!.Value.Y, Is.GreaterThanOrEqualTo(0));
        Bild("96-generator-klein");
    }

    [AvaloniaTest]
    public void Neue_Vorlage_wird_in_der_Uebersicht_gezeigt()
    {
        StartenMitTresor();
        Haupt.VorlagenCommand.Execute(null);
        Warten();
        var liste = (VorlagenDialog)Haupt.Dialog!;
        for (int i = 0; i < 9; i++) liste.KopierenCommand.Execute(liste.Eintraege[0]);
        Warten();
        Klick("+ Neue Vorlage");
        Tippen("Zahnarzt");
        ((VorlageBearbeitenDialog)Haupt.Dialog!).Felder[0].Bezeichnung = "Telefon";
        Klick("Speichern");
        Assert.That(Haupt.Dialog, Is.SameAs(liste));
        var zeile = Fenster.GetVisualDescendants().OfType<Border>().Single(b => b.DataContext is VorlagenZeile { Name: "Zahnarzt" } && b.Classes.Contains("vorlagenzeile"));
        var bereich = zeile.FindAncestorOfType<ScrollViewer>()!;
        Assert.That(bereich.Offset.Y, Is.GreaterThan(0));
        Assert.That(zeile.TranslatePoint(new Point(0, zeile.Bounds.Height), bereich)!.Value.Y, Is.InRange(zeile.Bounds.Height, bereich.Bounds.Height + 1));
        Bild("98-neue-vorlage");
    }

    // ---- Vorlagen für neue Tresore ----

    private sealed class Schutz : Plattform
    {
        public override byte[] Schuetzen(byte[] daten) => [.. daten.Select(b => (byte)(b ^ 0x5A))];
        public override byte[] Entschuetzen(byte[] daten) => Schuetzen(daten);
    }

    private Vorlagensammlung Sammlung => new(Path.Combine(Ordner, "x", "vorlagen.dat"), new Schutz());
    private static Tresorverwaltung Neu(IReadOnlyList<Vorlage>? vorlagen = null) => new(TresorDokument.Neu(vorlagen));
    private static VorlagenFeld F(string name) => new(name, Feldtyp.Text, false);

    /// <summary>Wie in Tresoren bis Version 1.3.1: eigene Kennungen, kein Zeitpunkt.</summary>
    private static Tresorverwaltung Alt() => Neu([.. Vorlage.Mitgeliefert.Select(v => v.Kopie(v.Name))]);

    [AvaloniaTest]
    public void Abgleich_bringt_Vorlagen_und_neue_Felder_in_vorhandene_Tresore()
    {
        var (a, b) = (Alt(), Alt());
        Sammlung.Abgleichen(a);
        Sammlung.Abgleichen(b);
        var login = b.Dokument.Vorlagen[0];
        var schublade = b.SchubladeAnlegen(b.Dokument.Wurzel.Id, "Shop", login);
        schublade.Felder[1].Wert = "max";

        var vorher = a.Dokument.Vorlagen.ToList();
        a.VorlageKopieren(vorher[1].Id);
        a.VorlageAendern(vorher[0].Id, "Zugang", [vorher[0].Felder[0], .. vorher[0].Felder.Skip(2), F("Kundennummer")]);
        Sammlung.Uebertragen(vorher, a.Dokument.Vorlagen);
        Assert.That(File.ReadAllText(Path.Combine(Ordner, "x", "vorlagen.dat")), Does.Not.Contain("Kundennummer"));

        var ergebnis = Sammlung.Abgleichen(b);
        Assert.That(ergebnis.Uebernommen, Is.EquivalentTo(new[] { "Zugang", "Bankverbindung_01" }));
        Assert.That(b.Dokument.Vorlagen.Select(v => v.Name), Is.EquivalentTo(a.Dokument.Vorlagen.Select(v => v.Name)));
        Assert.That(b.VorlageSuchen(schublade.VorlageId)!.Name, Is.EqualTo("Zugang"));
        Assert.That(schublade.Felder.Select(f => (f.Bezeichnung, f.Wert)), Does.Contain(("Kundennummer", "")).And.Contain(("Benutzername", "max")), "Ausgefülltes bleibt");
        Assert.That(Sammlung.Abgleichen(b), Has.Property("Geaendert").False);
        Assert.That(Sammlung.Abgleichen(a), Has.Property("Geaendert").False);
    }

    [AvaloniaTest]
    public void Abgleich_mit_dem_Stand_aus_Version_1_3_1()
    {
        // A hat ein Feld ergänzt, B ist unverändert, C hat ein anderes ergänzt. Zeitpunkte gab es noch nicht.
        Tresorverwaltung Mit(string? feld)
        {
            var v = Alt();
            if (feld is not null) v.Dokument.Vorlagen[0] = v.Dokument.Vorlagen[0] with { Felder = [.. v.Dokument.Vorlagen[0].Felder, F(feld)] };
            return v;
        }
        string Felder(Tresorverwaltung v) => string.Join(" ", v.Dokument.Vorlagen.Single(x => x.Name == "Account-Login").Felder.Skip(4).Select(f => f.Bezeichnung));
        var (a, b, c) = (Mit("Kunde"), Mit(null), Mit("Filiale"));
        Sammlung.Abgleichen(b);
        Sammlung.Abgleichen(a);
        Sammlung.Abgleichen(b);
        Assert.That(Felder(b), Is.EqualTo("Kunde"));
        Sammlung.Abgleichen(c);
        Assert.That(Felder(c), Is.EqualTo("Filiale Kunde"));
        Sammlung.Abgleichen(a);
        Assert.That(Felder(a), Is.EqualTo("Filiale Kunde"));
    }

    [AvaloniaTest]
    public void Geloeschte_Vorlage_fehlt_in_neuen_und_bleibt_in_vorhandenen_Tresoren()
    {
        var (a, b) = (Neu(), Neu());
        Sammlung.Abgleichen(a);
        var vorher = a.Dokument.Vorlagen.ToList();
        a.VorlageLoeschen(vorher[2].Id);
        Sammlung.Uebertragen(vorher, a.Dokument.Vorlagen);
        Sammlung.Abgleichen(b);
        Assert.That(b.Dokument.Vorlagen, Has.Count.EqualTo(3));
        Assert.That(Sammlung.FuerNeuenTresor.Select(v => v.Name), Is.EqualTo(new[] { "Account-Login", "Bankverbindung" }));
        Sammlung.Abgleichen(a);
        Assert.That(a.Dokument.Vorlagen, Has.Count.EqualTo(2), "kommt auch über einen anderen Tresor nicht zurück");
    }

    [AvaloniaTest]
    public void Vorhandener_Tresor_zeigt_nach_dem_Oeffnen_die_Vorlagen_des_anderen()
    {
        string b = Path.Combine(Ordner, "B.ylkm");
        TresorSitzung.Erstellen(new DateiSpeicher(b), Passwort).Dispose();
        StartenMitTresor();
        Assert.That(Tresor.Uebernahmetext, Is.Null);
        Haupt.VorlagenCommand.Execute(null);
        Warten();
        var liste = (VorlagenDialog)Haupt.Dialog!;
        liste.KopierenCommand.Execute(liste.Eintraege[0]);
        Warten();
        liste.BearbeitenCommand.Execute(liste.Eintraege.Single(v => v.Name == "Kreditkarte"));
        Warten();
        Klick("+ Feld hinzufügen");
        Tippen("Kreditrahmen");
        Klick("Speichern");
        Klick("Schließen");

        Dateien.Pfad = b;
        Haupt.TresorOeffnenCommand.Execute(null);
        WartenBis(() => Haupt.Inhalt is StartViewModel);
        ((StartViewModel)Haupt.Inhalt).Passwort = Passwort;
        ((StartViewModel)Haupt.Inhalt).OeffnenCommand.Execute(null);
        WartenBis(() => Haupt.Inhalt is TresorViewModel);
        Assert.That(Tresor.Vorlagen.Select(v => v.Name), Does.Contain("Account-Login_01"));
        Assert.That(Tresor.Vorlagen.Single(v => v.Name == "Kreditkarte").Felder[^1].Bezeichnung, Is.EqualTo("Kreditrahmen"));
        Assert.That(Finden<TextBlock>("Uebernahmehinweis").IsEffectivelyVisible, Is.True);
        Bild("99-uebernommen");

        Haupt.SperrenCommand.Execute(null);
        WartenBis(() => Haupt.Inhalt is StartViewModel);
        using var sitzung = TresorSitzung.Oeffnen(new DateiSpeicher(b), Passwort);
        Assert.That(sitzung.Verwaltung.Dokument.Vorlagen, Has.Count.EqualTo(4), "ist auch gespeichert");
    }

    [AvaloniaTest]
    public void Neuer_Tresor_erhaelt_die_eigenen_Vorlagen()
    {
        StartenMitTresor();
        Haupt.VorlagenCommand.Execute(null);
        Warten();
        Klick("+ Neue Vorlage");
        Tippen("WLAN");
        ((VorlageBearbeitenDialog)Haupt.Dialog!).Felder[0].Bezeichnung = "Schlüssel";
        Klick("Speichern");
        Klick("Schließen");
        Dateien.Pfad = Path.Combine(Ordner, "B.ylkm");
        Haupt.NeuerTresorCommand.Execute(null);
        WartenBis(() => Haupt.Inhalt is StartViewModel);
        var start = (StartViewModel)Haupt.Inhalt;
        (start.Passwort, start.Wiederholung) = (Passwort, Passwort);
        start.AnlegenCommand.Execute(null);
        WartenBis(() => Haupt.Inhalt is TresorViewModel);
        Assert.That(Tresor.Tresorname, Is.EqualTo("B"));
        Assert.That(Tresor.Vorlagen.Select(v => v.Name), Does.Contain("WLAN").And.Contain("Kreditkarte"));
    }

    [AvaloniaTest]
    public void Staerke_ist_farbig_und_Wortschatz_waehlbar()
    {
        StartenMitTresor();
        Haupt.GeneratorCommand.Execute(null);
        Warten();
        var g = (GeneratorDialog)Haupt.Dialog!;
        g.Laenge = 6;
        Assert.That((g.IstSchwach, g.IstMittel, g.IstGut), Is.EqualTo((true, false, false)));
        Bild("99-schwach");
        g.Laenge = 10;
        Assert.That((g.IstSchwach, g.IstMittel, g.IstGut), Is.EqualTo((false, true, false)));
        Bild("99-mittel");
        g.Reiter = 1;
        g.Wortschatz = WortschatzWahl.Alle[3];
        Assert.That((g.Woerter, g.Vorschau.Split('-').Length, g.IstGut), Is.EqualTo((10, 10, true)));
        Application.Current!.RequestedThemeVariant = ThemeVariant.Dark;
        Bild("99-aussprechbar");
        var auswahl = Finden<ComboBox>("Wortschatz");
        auswahl.IsDropDownOpen = true;
        Warten();
        Taste(Key.Up);
        Bild("99-wortschatz");
        auswahl.IsDropDownOpen = false;
        g.Wortschatz = WortschatzWahl.Alle[2];
        Assert.That(g.Woerter, Is.EqualTo(6));
    }
}
