using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using Ylkm.UI.Dienste;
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
            var schutz = new Bildschirmschutz(plattform, fenster);
            var haupt = new HauptViewModel(new Dateiauswahl(fenster), plattform.Zwischenablage(fenster), new Webadressen(fenster),
                einstellungen, startdatei)
                {
                    Bildschirme = () => string.Join(", ", fenster.Screens.All.Select(s => $"{s.Bounds.Width}×{s.Bounds.Height} ({s.Scaling * 100:0} %)")),
                    BildschirmschutzSetzen = schutz.Setzen,
                    Vorlagensammlung = new Vorlagensammlung(Vorlagensammlung.Standardpfad, plattform),
                };
            haupt.ErscheinungAnwenden();
            plattform.BeiSperreRufen(() => Dispatcher.UIThread.Post(haupt.SofortSperren));
            fenster.LageWiederherstellen(einstellungen.Fenster);
            fenster.DataContext = haupt;
            desktop.MainWindow = fenster;
        }
        base.OnFrameworkInitializationCompleted();
    }
}
