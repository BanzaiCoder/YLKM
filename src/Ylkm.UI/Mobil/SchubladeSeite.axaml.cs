using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Ylkm.UI.ViewModels;

namespace Ylkm.UI.Mobil;

/// <summary>Eine Tresorschublade, ansehen oder bearbeiten.</summary>
public sealed partial class SchubladeSeite : UserControl
{
    private MobilViewModel? _mobil;
    private SchubladeViewModel? _schublade;

    public SchubladeSeite()
    {
        InitializeComponent();
        AddHandler(LostFocusEvent, (_, e) =>
        {
            if (e.Source is TextBox { DataContext: FeldEntwurf entwurf }) entwurf.Verlassen();
        }, RoutingStrategies.Bubble, handledEventsToo: true);
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_mobil is not null) _mobil.PropertyChanged -= MobilGeaendert;
        _mobil = DataContext as MobilViewModel;
        if (_mobil is not null) _mobil.PropertyChanged += MobilGeaendert;
        SchubladeWechseln();
    }

    private void MobilGeaendert(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(MobilViewModel.Offen) or "") SchubladeWechseln();
    }

    private void SchubladeWechseln()
    {
        if (_schublade == _mobil?.Offen) return;
        if (_schublade is not null)
        {
            _schublade.FeldZeigen -= FeldZeigen;
            _schublade.InhaltZeigen -= InhaltZeigen;
            _schublade.NameZeigen -= NameZeigen;
        }
        _schublade = _mobil?.Offen;
        if (_schublade is null) return;
        _schublade.FeldZeigen += FeldZeigen;
        _schublade.InhaltZeigen += InhaltZeigen;
        _schublade.NameZeigen += NameZeigen;
    }

    /// <summary>Der Titel fehlt: Er steht hier in den Funktionen des Feldes.</summary>
    private void FeldZeigen(FeldEntwurf feld) => Dispatcher.UIThread.Post(() => _mobil?.Feldfunktionen(feld), DispatcherPriority.Loaded);

    private void InhaltZeigen(FeldEntwurf feld) => Dispatcher.UIThread.Post(() =>
        this.GetVisualDescendants().OfType<TextBox>().FirstOrDefault(t => t.DataContext == feld)?.Focus(), DispatcherPriority.Loaded);

    private void NameZeigen() => Dispatcher.UIThread.Post(() =>
        this.GetVisualDescendants().OfType<TextBox>().FirstOrDefault(t => t.Name == "NameFeld")?.Focus(), DispatcherPriority.Loaded);
}
