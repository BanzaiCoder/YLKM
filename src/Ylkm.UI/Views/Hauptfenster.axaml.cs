using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Ylkm.UI.Dienste;
using Ylkm.UI.ViewModels;

namespace Ylkm.UI.Views;

public sealed partial class Hauptfenster : Window
{
    private HauptViewModel? _haupt;
    private bool _darfSchliessen;
    private bool _fragtGerade;

    private PixelPoint _position;
    private Size _groesse;

    public Hauptfenster()
    {
        InitializeComponent();
        PositionChanged += (_, _) => LageMerken();
        SizeChanged += (_, _) => LageMerken();
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_haupt is not null) _haupt.SpracheGewechselt -= Neu;
        _haupt = DataContext as HauptViewModel;
        if (_haupt is not null) _haupt.SpracheGewechselt += Neu;
    }

    /// <summary>In der neuen Anzeigesprache.</summary>
    private void Neu() => Content = new HauptView();

    /// <summary>Vor dem Anzeigen aufrufen. Liegt die gemerkte Stelle auf keinem Bildschirm mehr, wird zentriert.</summary>
    public void LageWiederherstellen(Fensterlage? lage)
    {
        if (lage is null) return;
        Width = Math.Clamp(lage.Breite, MinWidth, 10000);
        Height = Math.Clamp(lage.Hoehe, MinHeight, 10000);
        _groesse = new Size(Width, Height);

        // Die Titelleiste muss zu greifen sein: ein Stück davon im nutzbaren Bereich eines Bildschirms
        var titelleiste = new PixelRect(lage.X + 40, lage.Y, 200, 30);
        if (Screens.All.Any(s => s.WorkingArea.Contains(titelleiste.TopLeft) || s.WorkingArea.Contains(titelleiste.BottomRight)))
        {
            WindowStartupLocation = WindowStartupLocation.Manual;
            Position = _position = new PixelPoint(lage.X, lage.Y);
        }
        if (lage.Maximiert) WindowState = WindowState.Maximized;
    }

    // Beim Maximieren melden manche Systeme erst die neue Größe und dann den neuen Zustand, daher verzögert
    private void LageMerken() => Dispatcher.UIThread.Post(() =>
    {
        if (!IsVisible || WindowState != WindowState.Normal) return;
        _position = Position;
        _groesse = ClientSize;
    }, DispatcherPriority.Background);

    private void LageSpeichern(HauptViewModel haupt)
    {
        if (_groesse == default) return;
        haupt.Einstellungen.Fenster = new Fensterlage(_position.X, _position.Y, _groesse.Width, _groesse.Height, WindowState == WindowState.Maximized);
        haupt.Einstellungen.Speichern();
    }

    protected override async void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);
        if (_darfSchliessen || DataContext is not HauptViewModel haupt) return;

        if (e.CloseReason == WindowCloseReason.OSShutdown)
        {
            // Windows wartet beim Abmelden und Herunterfahren nicht auf eine Antwort.
            LageSpeichern(haupt);
            haupt.SofortSperren();
            _ = haupt.Kopieren.AllesLoeschenAsync();
            return;
        }

        // Die Rückfrage braucht Zeit, das Schließen wird deshalb erst abgebrochen und dann wiederholt.
        e.Cancel = true;
        if (_fragtGerade) return;
        _fragtGerade = true;
        try
        {
            while (haupt.Arbeitet) await Task.Delay(50); // z. B. Wechsel des Master-Passworts
            if (!await haupt.DarfBeendetWerdenAsync()) return;
            LageSpeichern(haupt);
            await haupt.BeendenAsync();
            _darfSchliessen = true;
            Dispatcher.UIThread.Post(Close);
        }
        finally
        {
            _fragtGerade = false;
        }
    }
}
