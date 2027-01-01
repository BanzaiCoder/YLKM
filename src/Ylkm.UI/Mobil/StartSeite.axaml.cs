using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.Interactivity;
using Ylkm.UI.ViewModels;

namespace Ylkm.UI.Mobil;

/// <summary>Tresor öffnen oder anlegen.</summary>
public sealed partial class StartSeite : UserControl
{
    private StartViewModel? _start;

    public StartSeite() => InitializeComponent();

    protected override void OnLoaded(RoutedEventArgs e)
    {
        base.OnLoaded(e);
        FokusSetzen();
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_start is not null) _start.PropertyChanged -= StartGeaendert;
        _start = DataContext as StartViewModel;
        if (_start is not null) _start.PropertyChanged += StartGeaendert;
        Dispatcher.UIThread.Post(FokusSetzen, DispatcherPriority.Loaded);
    }

    private void StartGeaendert(object? sender, PropertyChangedEventArgs e)
    {
        // Nach einem falschen Passwort gleich weitertippen können
        if (e.PropertyName is nameof(StartViewModel.Arbeitet) && !_start!.Arbeitet)
            Dispatcher.UIThread.Post(FokusSetzen, DispatcherPriority.Loaded);
    }

    private void FokusSetzen() => (_start is { IstNeu: true } ? NeuPasswort : OeffnenPasswort).Focus();
}
