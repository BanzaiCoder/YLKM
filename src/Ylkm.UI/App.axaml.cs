using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using Ylkm.UI.Dienste;
using Ylkm.UI.Mobil;
using Ylkm.UI.ViewModels;
using Ylkm.UI.Views;

namespace Ylkm.UI;

public sealed class App(Plattform plattform) : Application
{
    /// <summary>Für Vorschau und Tests.</summary>
    public App() : this(new Plattform()) { }

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var fenster = new Hauptfenster();
            string? startdatei = desktop.Args is [var datei, ..] && File.Exists(datei) ? Path.GetFullPath(datei) : null;
            var einstellungen = Einstellungen.LadenMitUebernahme();
            Core.Sprache.Setzen(einstellungen.Sprache);
            Bildschirmschutz? schutz = null;
            var haupt = new HauptViewModel(new Dateiauswahl(fenster), plattform.Zwischenablage(fenster), new Webadressen(fenster),
                einstellungen, startdatei, dateien: plattform.Dateien)
                {
                    Bildschirme = () => string.Join(", ", fenster.Screens.All.Select(s => $"{s.Bounds.Width}×{s.Bounds.Height} ({s.Scaling * 100:0} %)")),
                    BildschirmschutzSetzen = aktiv => schutz!.Setzen(aktiv),
                    Vorlagensammlung = new Vorlagensammlung(Vorlagensammlung.Standardpfad, plattform),
                };
            haupt.ErscheinungAnwenden();
            plattform.BeiSperreRufen(() => SofortSperren(haupt));
            plattform.AufnahmeschutzFehlt = () => haupt.AufnahmeschutzFehlt = true;
            schutz = new Bildschirmschutz(plattform, fenster);
            fenster.LageWiederherstellen(einstellungen.Fenster);
            fenster.DataContext = haupt;
            desktop.MainWindow = fenster;
        }
        else if (ApplicationLifetime is IActivityApplicationLifetime mobil && plattform is Mobilgeraet geraet)
        {
            var einstellungen = Einstellungen.Laden(Einstellungen.Standardpfad);
            Core.Sprache.Setzen(einstellungen.Sprache);
            var haupt = new HauptViewModel(geraet.Dateiauswahl, geraet.Zwischenablage(), geraet.Webadressen,
                einstellungen, zeiten: new Zeiten { Uhr = geraet.Uhr }, dateien: geraet.Dateien)
            {
                IstMobil = true,
                Bildschirme = () => geraet.Bildschirm,
                Fingerabdruck = geraet.Fingerabdruck,
                BildschirmschutzSetzen = geraet.AufnahmenVerhindern,
                AnwendungBeenden = geraet.Beenden,
                LeistenAnpassen = geraet.LeistenAnpassen,
                Vorlagensammlung = new Vorlagensammlung(Vorlagensammlung.Standardpfad, geraet),
            };
            haupt.ErscheinungAnwenden();
            geraet.BeiSperreRufen(() => SofortSperren(haupt));
            geraet.Starten(haupt);
            // Die Ansicht entsteht mit jeder Aktivität neu, der Zustand bleibt
            var bedienung = new MobilViewModel(haupt);
            mobil.MainViewFactory = () => new MobilView { DataContext = bedienung };
        }
        base.OnFrameworkInitializationCompleted();
    }

    /// <summary>Wartet kurz, bis wirklich gesperrt ist: Gleich danach kann der Rechner schon schlafen.</summary>
    private static void SofortSperren(HauptViewModel haupt)
    {
        try { Dispatcher.UIThread.Invoke(haupt.SofortSperren, DispatcherPriority.Send, CancellationToken.None, TimeSpan.FromSeconds(1.5)); }
        catch (TimeoutException) { Dispatcher.UIThread.Post(haupt.SofortSperren, DispatcherPriority.Send); } // sobald es geht
    }
}
