global using NUnit.Framework;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Ylkm.Core;
using Ylkm.Core.Speicherung;
using Ylkm.UI.Dienste;
using Ylkm.UI.Mobil;
using Ylkm.UI.Tests;
using Ylkm.UI.ViewModels;
using Ylkm.UI.Views;

[assembly: AvaloniaTestApplication(typeof(TestStart))]

namespace Ylkm.UI.Tests;

public static class TestStart
{
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure(() => new App()).UseSkia().WithInterFont()
        .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
}

/// <summary>Startet die echte Oberfläche ohne sichtbares Fenster und bedient sie mit Maus und Tastatur.</summary>
public abstract class OberflaechenTest
{
    protected const string Passwort = "k7#Rw!x9Lq2v";

    protected string Ordner { get; private set; } = "";
    protected string Pfad { get; private set; } = "";
    protected Hauptfenster Fenster { get; private set; } = null!;
    protected HauptViewModel Haupt { get; private set; } = null!;
    protected Auswahl Dateien { get; } = new();
    protected Ablage Zwischenablage { get; } = new();
    protected List<Uri> Geoeffnet { get; } = [];
    protected Zeiten Zeiten { get; set; } = new();
    protected TresorViewModel Tresor => (TresorViewModel)Haupt.Inhalt;

    [SetUp]
    public void OrdnerAnlegen()
    {
        Ordner = Directory.CreateTempSubdirectory("tresortest").FullName;
        Pfad = Path.Combine(Ordner, "Test.ylkm");
    }

    [TearDown]
    public void Aufraeumen()
    {
        _ = Haupt?.BeendenAsync();
        Sprache.Setzen(Sprache.Deutsch);
        Directory.Delete(Ordner, recursive: true);
    }

    protected void Starten(string? datei = null)
    {
        Fenster = new Hauptfenster();
        Fenster.LageWiederherstellen(Einstellungen.Laden(Path.Combine(Ordner, "einstellungen.json")).Fenster);
        Haupt = NeuesHaupt(datei);
        Fenster.DataContext = Haupt;
        Fenster.Show();
        Warten();
    }

    protected void MobilStarten(double breite, double hoehe, string? datei)
    {
        Fenster = new Hauptfenster { MinWidth = 0, MinHeight = 0, Width = breite, Height = hoehe };
        Haupt = new HauptViewModel(Dateien, Zwischenablage, new Browser(Geoeffnet), Einstellungen.Laden(Path.Combine(Ordner, "einstellungen.json")), datei, Zeiten) { IstMobil = true, Fingerabdruck = Finger };
        Fenster.DataContext = Haupt;
        Mobil = new MobilViewModel(Haupt);
        Fenster.Content = new MobilView { DataContext = Mobil };
        Fenster.Show();
        Warten();
    }

    protected MobilViewModel Mobil { get; private set; } = null!;
    protected Fingerattrappe? Finger { get; set; }

    protected HauptViewModel NeuesHaupt(string? datei = null) => new(Dateien, Zwischenablage, new Browser(Geoeffnet),
        Einstellungen.Laden(Path.Combine(Ordner, "einstellungen.json")), datei, Zeiten);

    protected void StartenMitTresor()
    {
        TresorSitzung.Erstellen(new DateiSpeicher(Pfad), Passwort).Dispose();
        Starten(Pfad);
        Tippen(Passwort);
        Taste(Key.Enter);
        WartenBis(() => Haupt.Inhalt is TresorViewModel);
    }

    protected static void Warten()
    {
        for (int i = 0; i < 5; i++)
        {
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        }
    }

    /// <summary>Lässt Zeit vergehen, in der auch Zeitgeber der Oberfläche auslösen.</summary>
    protected static void Verstreichen(int millisekunden)
    {
        using var ende = new CancellationTokenSource(millisekunden);
        Dispatcher.UIThread.MainLoop(ende.Token);
    }

    protected static void WartenBis(Func<bool> bedingung)
    {
        for (int i = 0; i < 500 && !bedingung(); i++)
        {
            Verstreichen(20);
        }
        Assert.That(bedingung(), Is.True, "Zeit abgelaufen");
        Warten();
    }

    protected void Tippen(string text) { Fenster.KeyTextInput(text); Warten(); }

    protected void Taste(Key taste, RawInputModifiers zusatz = RawInputModifiers.None)
    {
        Fenster.KeyPress(taste, zusatz, PhysicalKey.None, null);
        Fenster.KeyRelease(taste, zusatz, PhysicalKey.None, null);
        Warten();
    }

    protected Button Knopf(string text) => Fenster.GetVisualDescendants().OfType<Button>()
        .Where(b => b.Content as string == text && b.IsEffectivelyVisible)
        .OrderByDescending(b => b.IsEffectivelyEnabled).First(); // der hinter einem Dialog ist gesperrt

    protected void Klick(string knopf)
    {
        var b = Knopf(knopf);
        Assert.That(b.IsEffectivelyEnabled, Is.True, $"Knopf „{knopf}“ ist gesperrt");
        b.BringIntoView();
        Warten();
        var mitte = b.TranslatePoint(new Point(b.Bounds.Width / 2, b.Bounds.Height / 2), Fenster)!.Value;
        Fenster.MouseDown(mitte, MouseButton.Left);
        Fenster.MouseUp(mitte, MouseButton.Left);
        Warten();
    }

    /// <summary>Über das Tastenkürzel anlegen, wie es ein Benutzer tun würde.</summary>
    protected void Anlegen(string name, bool verzeichnis, string? vorlage = null)
    {
        Taste(Key.N, verzeichnis ? RawInputModifiers.Control | RawInputModifiers.Shift : RawInputModifiers.Control);
        Assert.That(Haupt.Dialog, Is.InstanceOf<NameDialog>());
        if (vorlage is not null) ((NameDialog)Haupt.Dialog!).Vorlage = ((NameDialog)Haupt.Dialog!).Vorlagen!.Single(v => v.Name == vorlage);
        Tippen(name);
        Taste(Key.Enter);
        Assert.That(Haupt.Dialog, Is.Null);
    }

    protected KnotenViewModel Knoten(string name)
    {
        return Suchen(Tresor.Baum) ?? throw new AssertionException($"„{name}“ fehlt im Baum");
        KnotenViewModel? Suchen(IEnumerable<KnotenViewModel> liste) =>
            liste.Select(k => k.Name == name ? k : Suchen(k.Kinder)).FirstOrDefault(k => k is not null);
    }

    /// <param name="hoehe">0 = oberer, 1 = unterer Rand der Zeile.</param>
    protected Point Zeile(string name, double hoehe = 0.5)
    {
        var text = Fenster.GetVisualDescendants().OfType<TreeViewItem>().Single(t => ((KnotenViewModel)t.DataContext!).Name == name)
            .GetVisualDescendants().OfType<Control>().First(c => c.Name == "PART_LayoutRoot");
        return text.TranslatePoint(new Point(120, text.Bounds.Height * hoehe), Fenster)!.Value;
    }

    protected void Ziehen(Point von, Point nach)
    {
        Fenster.MouseDown(von, MouseButton.Left);
        for (int i = 1; i <= 5; i++) Fenster.MouseMove(von + (nach - von) * (i / 5.0), RawInputModifiers.LeftMouseButton);
        Warten();
    }

    protected void Loslassen(Point ort) { Fenster.MouseUp(ort, MouseButton.Left); Warten(); }

    protected string BaumAlsText() => BaumAlsText(Tresor.Baum);

    protected static string BaumAlsText(IEnumerable<KnotenViewModel> baum)
    {
        return Text(baum);
        static string Text(IEnumerable<KnotenViewModel> liste) =>
            string.Join(" ", liste.Select(k => k.Kinder.Count > 0 ? $"{k.Name}[{Text(k.Kinder)}]" : k.Name));
    }

    /// <summary>Bilder nur ablegen, wenn die Umgebungsvariable TRESOR_BILDER einen Ordner nennt.</summary>
    protected void Bild(string name)
    {
        if (Environment.GetEnvironmentVariable("TRESOR_BILDER") is not { } ordner) return;
        Warten();
#pragma warning disable CS0618 // die einfache Variante genügt hier
        Fenster.CaptureRenderedFrame()!.Save(Path.Combine(ordner, name + ".png"));
#pragma warning restore CS0618
    }

    protected sealed class Fingerattrappe : IFingerabdruck
    {
        public Dictionary<string, byte[]> Abgelegt { get; } = [];
        public bool Verfuegbar { get; set; } = true;
        public bool BrichtAb { get; set; }
        public int Bestaetigt { get; private set; }
        public bool Eingerichtet(string ort) => Abgelegt.ContainsKey(ort);
        public Task<bool> EinrichtenAsync(string ort, byte[] schluessel)
        {
            if (BrichtAb) return Task.FromResult(false);
            Bestaetigt++;
            Abgelegt[ort] = [.. schluessel];
            return Task.FromResult(true);
        }
        public Task<byte[]?> LesenAsync(string ort) => Task.FromResult(BrichtAb ? null : Abgelegt[ort].ToArray());
        public void Entfernen(string ort) => Abgelegt.Remove(ort);
        public void Abbrechen() { }
    }

    /// <summary>Merkt sich den Inhalt wie die Zwischenablage von Windows.</summary>
    protected sealed class Ablage : IZwischenablage
    {
        private bool _eigen;
        public string? Inhalt { get; private set; }
        public void VonAnderemProgramm(string text) => (Inhalt, _eigen) = (text, false);
        public Task SetzenAsync(string text, TimeSpan? loeschenNach) { (Inhalt, _eigen) = (text, true); return Task.CompletedTask; }
        public Task<bool> IstUnveraendertAsync() => Task.FromResult(_eigen);
        public Task LeerenAsync() { (Inhalt, _eigen) = (null, false); return Task.CompletedTask; }
    }

    private sealed class Browser(List<Uri> geoeffnet) : IWebadressen
    {
        public Task OeffnenAsync(Uri adresse) { geoeffnet.Add(adresse); return Task.CompletedTask; }
        public Task OrdnerOeffnenAsync(string pfad) => OeffnenAsync(new Uri(pfad));
    }

    protected sealed class Auswahl : IDateiauswahl
    {
        public string? Pfad { get; set; }
        public Task<string?> OeffnenAsync() => Task.FromResult(Pfad);
        public Task<string?> NeuAsync(string vorschlag = "Mein Tresor") => Task.FromResult(Pfad);
        public string? Austauschpfad { get; set; }
        public Task<string?> ImportAsync() => Task.FromResult(Austauschpfad);
        public string? Schluesseldatei { get; set; }
        public Task<string?> SchluesseldateiAsync() => Task.FromResult(Schluesseldatei);
        public Task<string?> ExportAsync(string vorschlag, string endung) => Task.FromResult(Austauschpfad is null ? null : Path.ChangeExtension(Austauschpfad, endung));
    }
}
